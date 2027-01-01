"""Validated HTTP byte ranges with one optional keep-alive transport per worker."""

from contextlib import contextmanager
from http.client import HTTPConnection, HTTPException, HTTPSConnection
from email.utils import parsedate_to_datetime
import time
import re
from urllib.parse import urlsplit

from yt_dlp.networking import Request, Response
from yt_dlp.networking.exceptions import HTTPError
from yt_dlp.utils.networking import HTTPHeaderDict
from localize import tr
from range_cache import UnsafeResume
from range_plan import MIB


class NotSegmentable(Exception):
    """A probe determined that the normal downloader should handle this source."""


class ServerBusy(Exception):
    def __init__(self, status, headers):
        super().__init__(tr("range.denied", status))
        self.status = status
        self.headers = headers


def retry_after(exc):
    headers = getattr(exc, "headers", None)
    if headers is None:
        headers = getattr(getattr(exc, "response", None), "headers", {})
    value = headers.get("Retry-After", "")
    try:
        if value.isdigit():
            return int(value)
        return max(0, parsedate_to_datetime(value).timestamp() - time.time())
    except (ValueError, TypeError, OverflowError):
        return 0


class RemoteFile:
    def __init__(self, fd, info, limit, strict):
        self.ydl = fd.ydl
        self.url = info["url"]
        self.parts = urlsplit(self.url)
        self.limit = limit
        self.headers = HTTPHeaderDict(info.get("http_headers") or {})
        self.headers["Accept-Encoding"] = "identity"
        self.validator = None
        with self.request(0, 0) as reply:
            match = re.fullmatch(
                r"bytes 0-0/(\d+)", reply.headers.get("Content-Range", ""), re.I
            )
            if reply.status != 206:
                raise NotSegmentable(tr("range.unsupported", reply.status))
            if (
                not match
                or len(reply.read(2)) != 1
                or reply.headers.get("Content-Encoding", "identity").lower()
                != "identity"
            ):
                raise NotSegmentable(tr("range.invalid"))
            self.size = int(match[1])
            self.etag = reply.headers.get("ETag", "")
            self.modified = reply.headers.get("Last-Modified")
            self.validator = (
                self.etag
                if self.etag and not self.etag.startswith("W/")
                else self.modified
            )
            # Keep proxies, redirects, site state and custom routing inside yt-dlp.
            self.direct = (
                reply.url == self.url
                and not self.ydl.proxies.get("all")
                and not self.ydl.proxies.get(self.parts.scheme)
                and not self.ydl.cookiejar
                and self.url.isascii()
                and not self.parts.username
                and not self.parts.password
                and not any(
                    k in self.headers
                    for k in ("Authorization", "Cookie", "Proxy-Authorization", "Host")
                )
            )
        if self.size < MIB and not strict:
            raise NotSegmentable(tr("range.small"))
        if self.size < 2:
            raise NotSegmentable(tr("range.tooSmall"))

    def request_headers(self, start, end):
        headers = HTTPHeaderDict(self.headers)
        headers["Range"] = f"bytes={start}-{end}"
        if self.validator:
            headers["If-Range"] = self.validator
        return headers

    def request(self, start, end):
        return self.ydl.urlopen(
            Request(self.url, headers=self.request_headers(start, end))
        )

    def validate(self, resp, start, end):
        status = resp.status
        headers = resp.headers
        if status in (429, 503):
            raise ServerBusy(status, headers)
        if (
            status != 206
            or headers.get("Content-Range", "").lower()
            != f"bytes {start}-{end}/{self.size}"
            or headers.get("Content-Encoding", "identity").lower() != "identity"
            or (self.etag and headers.get("ETag", self.etag) != self.etag)
            or (
                self.modified
                and headers.get("Last-Modified", self.modified) != self.modified
            )
        ):
            raise UnsafeResume(tr("range.changed"))

    def sample(self, start, length):
        end = start + length - 1
        with self.request(start, end) as response:
            self.validate(response, start, end)
            data = response.read(length + 1)
            if len(data) != length:
                raise UnsafeResume(tr("resume.invalidRange"))
            return data


class RangeSession:
    """One downloader thread owns one session. Never pool across origins."""

    def __init__(self, remote):
        self.remote = remote
        self.conn = None
        self.direct = remote.direct

    def close(self):
        if self.conn is not None:
            self.conn.close()
            self.conn = None

    def open(self, start, end):
        if self.direct:
            url = self.remote.parts
            factory = HTTPSConnection if url.scheme == "https" else HTTPConnection
            if self.conn is None:
                self.conn = factory(url.hostname, url.port, timeout=22)
            headers = self.remote.request_headers(start, end)
            headers["Connection"] = "keep-alive"
            target = (url.path or "/") + ("?" + url.query if url.query else "")
            try:
                self.conn.request("GET", target, headers=dict(headers))
                response = self.conn.getresponse()
            except (OSError, HTTPException):
                self.close()
                self.direct = False
                raise
            if response.status >= 400 and response.status not in (429, 503):
                self.direct = False
                raise HTTPError(
                    Response(
                        response,
                        self.remote.url,
                        response.headers,
                        response.status,
                        response.reason,
                    )
                )
            if response.status in (429, 503) or (
                response.status < 300 and not response.headers.get("Set-Cookie")
            ):
                return response
            # Redirects and cookies still go through the same handler as the probe.
            response.close()
            self.close()
            self.direct = False
        return self.remote.request(start, end)

    @contextmanager
    def read_range(self, start, end):
        complete = False
        try:
            with self.open(start, end) as response:
                self.remote.validate(response, start, end)
                yield response
                complete = self.conn is None or response.isclosed()
        finally:
            # A live split shortens a previously issued request. Discard unread
            # response bytes with its connection instead of treating them as a reply.
            if not complete:
                self.close()
