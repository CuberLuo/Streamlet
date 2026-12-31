"""Crash-resumable byte extents, including the fixed-block layout used by 2.0–2.2."""

from dataclasses import dataclass
import hashlib
import json
import math
from pathlib import Path
import re
import shutil
import stat

from localize import tr
from range_plan import MIB


class UnsafeResume(Exception):
    """A transfer must stop without replacing an existing partial or final file."""


def positions(length):
    span = min(length, 4096)
    return [(x, span) for x in sorted({0, (length - span) // 2, length - span})]


def linked(path):
    try:
        return (
            bool(
                getattr(path.lstat(), "st_file_attributes", 0)
                & stat.FILE_ATTRIBUTE_REPARSE_POINT
            )
            or path.is_symlink()
        )
    except FileNotFoundError:
        return False


def stamp(path):
    s = path.stat()
    return s.st_size, s.st_mtime_ns, s.st_ino


@dataclass(frozen=True)
class Extent:
    start: int
    path: Path
    snapshot: tuple

    @property
    def end(self):
        return self.start + self.snapshot[0]

    def check(self):
        if linked(self.path) or self.snapshot != stamp(self.path):
            raise UnsafeResume(tr("resume.mergeChanged"))


class RangeCache:
    def __init__(self, target, legacy, info, remote, emit):
        self.target = Path(target)
        self.size = remote.size
        self.files = []
        self.extents = []
        self.prefix = 0
        legacy = Path(legacy)
        if legacy != self.target and (
            linked(legacy)
            or (legacy.is_file() and Path(str(target) + ".ytdl").exists())
        ):
            raise UnsafeResume(tr("resume.wrongType"))
        if legacy != self.target and legacy.is_file():
            old = Extent(0, legacy, stamp(legacy))
            if old.end > self.size:
                raise UnsafeResume(tr("resume.oversize"))
            if old.end:
                emit("stage", checking=True, phase="resume.checking")
                with legacy.open("rb") as source:
                    for pos, n in positions(old.end):
                        source.seek(pos)
                        if source.read(n) != remote.sample(pos, n):
                            raise UnsafeResume(tr("resume.mismatch"))
                if old.snapshot != stamp(legacy):
                    raise UnsafeResume(tr("resume.sourceChanged"))
                old.check()
            self.prefix = old.end
            self.files.append(old)
        identity = remote.validator
        if not identity:
            samples = b"".join(remote.sample(pos, n) for pos, n in positions(self.size))
            identity = "samples-" + hashlib.sha256(samples).hexdigest()
        # Block size is retained only for decoding v2 caches, never for scheduling.
        block = (
            math.ceil(self.size / (256 * MIB)) * MIB
            if self.size > 16 * MIB
            else MIB // 2
        )
        if self.size < MIB:
            block = math.ceil(self.size / min(4, remote.limit))
        ident = json.dumps(
            [
                self.target.name,
                self.size,
                block,
                identity,
                info.get("id"),
                info.get("format_id"),
            ],
            ensure_ascii=True,
        ).encode()
        key = hashlib.sha256(ident).hexdigest()[:24]
        self.directory = self.target.parent / (".streamlet-" + key)
        if linked(self.directory):
            raise UnsafeResume(tr("resume.redirected"))
        self.directory.mkdir(exist_ok=True)
        for path in self.directory.iterdir():
            if linked(path) or not path.is_file():
                raise UnsafeResume(tr("resume.linked"))
            if path.name in ("joining.tmp", "seeding.tmp"):
                continue
            match = re.fullmatch(r"(?:r([0-9]{1,19})|([0-9]{5,9}))\.part", path.name)
            if not match:
                raise UnsafeResume(tr("resume.wrongType"))
            start = int(match[1]) if match[1] else int(match[2]) * block
            entry = Extent(start, path, stamp(path))
            if entry.end > self.size or (match[2] and entry.snapshot[0] > block):
                raise UnsafeResume(tr("resume.oversize"))
            if entry.snapshot[0] or match[2]:
                self.files.append(entry)
        for piece in sorted(self.files, key=lambda x: x.start):
            if piece.start == piece.end:
                continue
            if self.extents and piece.start <= self.extents[-1][1]:
                left, end = self.extents[-1]
                self.extents[-1] = (left, max(end, piece.end))
            else:
                self.extents.append((piece.start, piece.end))

    def part(self, offset):
        return self.directory / f"r{offset}.part"

    def assemble(self, plan, emit):
        # New offset files only cover missing bytes. Earlier versions may have
        # saved an overlapping boundary block already represented by the prefix.
        records = list(self.files)
        cached_starts = {start for start, _ in self.extents}
        for item in plan.parts:
            if not item.got or item.start in cached_starts:
                continue
            path = self.part(item.start)
            extent = Extent(item.start, path, stamp(path))
            if extent.end != item.end:
                raise UnsafeResume(tr("resume.truncated"))
            records.append(extent)
        temp = self.directory / "joining.tmp"
        if linked(temp):
            raise UnsafeResume(tr("resume.linked"))
        if temp.exists():
            temp.unlink()
        pos = 0
        with temp.open("xb") as dest:
            for extent in sorted(records, key=lambda x: x.start):
                if not extent.snapshot[0]:
                    continue
                extent.check()
                if extent.start > pos:
                    raise UnsafeResume(tr("resume.truncated"))
                if extent.end <= pos:
                    continue
                with extent.path.open("rb") as source:
                    source.seek(pos - extent.start)
                    shutil.copyfileobj(source, dest, MIB)
                pos = extent.end
                if dest.tell() != pos:
                    raise UnsafeResume(tr("resume.truncated"))
        if pos != self.size or temp.stat().st_size != self.size:
            raise UnsafeResume(tr("resume.truncated"))
        for entry in records:
            if entry.snapshot[0]:
                entry.check()
        if self.target.exists():
            raise FileExistsError(str(self.target))
        temp.rename(self.target)
        # Once published, cleanup failures cannot invalidate the finished file.
        for entry in records:
            try:
                entry.check()
                entry.path.unlink()
            except (OSError, UnsafeResume):
                if entry.start == 0:
                    emit("warn", text=tr("resume.inUse"))
        try:
            self.directory.rmdir()
        except OSError:
            pass
