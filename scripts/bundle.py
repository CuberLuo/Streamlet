"""Assemble a Windows x64 offline runtime (Python, Node and shared FFmpeg)."""

import argparse
import hashlib
from io import BytesIO
from pathlib import Path
import shutil
import urllib.request
from zipfile import ZipFile, ZIP_DEFLATED, ZIP_STORED

URL = "https://api.nuget.org/v3-flatcontainer/python/3.13.12/python.3.13.12.nupkg"
DIGEST = "389c0228afbb3530f6cd079f5cec44139b1441dd51c85ec704f7a63f1c9f3802"


def build(out, nuget, ffmpeg, node):
    if not nuget.is_file():
        nuget.parent.mkdir(parents=True, exist_ok=True)
        urllib.request.urlretrieve(URL, nuget)
    if hashlib.sha256(nuget.read_bytes()).hexdigest() != DIGEST:
        raise ValueError("CPython package hash mismatch")
    out.parent.mkdir(parents=True, exist_ok=True)
    with ZipFile(out, "w", compression=ZIP_DEFLATED, compresslevel=6) as pack:
        with ZipFile(nuget) as z:
            memory = BytesIO()
            with ZipFile(
                memory, "w", compression=ZIP_DEFLATED, compresslevel=6
            ) as stdlib:
                for path in z.namelist():
                    if not path.startswith("tools/"):
                        continue
                    f = path[6:]
                    if f.startswith("Lib/") and not f.startswith(
                        (
                            "Lib/site-packages/",
                            "Lib/ensurepip/",
                            "Lib/test/",
                            "Lib/idlelib/",
                            "Lib/tkinter/",
                        )
                    ):
                        stdlib.writestr(f[4:], z.read(path))
                    if f in (
                        "python.exe",
                        "python3.dll",
                        "python313.dll",
                        "vcruntime140.dll",
                        "vcruntime140_1.dll",
                        "LICENSE.txt",
                    ) or f.startswith("DLLs/"):
                        pack.writestr("python/" + f, z.read(path))
            pack.writestr(
                "python/python313.zip", memory.getvalue(), compress_type=ZIP_STORED
            )
            pack.writestr("python/python313._pth", "python313.zip\nDLLs\n.\n")
        for name in ["ffmpeg.exe", "ffprobe.exe"]:
            pack.write(ffmpeg / name, "media/" + name)
        for dll in sorted(ffmpeg.glob("*.dll")):
            pack.write(dll, "media/" + dll.name)
        for file in ("LICENSE", "README.txt"):
            pack.write(ffmpeg.parent / file, "media/" + file)
        for file in ("node.exe", "LICENSE"):
            pack.write(node / file, "node/" + file)
        pack.writestr(
            "components.txt",
            "Python 3.13.12 from the Python Software Foundation\nhttps://www.python.org/\n"
            "FFmpeg 7.0.2 full shared, gyan.dev GPL build\nhttps://www.gyan.dev/ffmpeg/builds/\nhttps://ffmpeg.org/releases/ffmpeg-7.0.2.tar.xz\n"
            "Node.js 24.9.0\nhttps://nodejs.org/dist/v24.9.0/\nSee the included third-party license files.\n",
        )
    print(out, out.stat().st_size)


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("--out", type=Path, default=Path("runtime.zip"))
    parser.add_argument("--python", type=Path, default=Path("cpython.nupkg"))
    parser.add_argument(
        "--ffmpeg",
        type=Path,
        default=Path(shutil.which("ffmpeg") or "ffmpeg.exe").parent,
    )
    parser.add_argument(
        "--node", type=Path, default=Path(shutil.which("node") or "node.exe").parent
    )
    a = parser.parse_args()
    build(a.out, a.python, a.ffmpeg, a.node)
