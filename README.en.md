# Streamlet

[简体中文](README.md) · **English** · [繁體中文](README.zh-TW.md)

Streamlet is a native Windows desktop downloader built on [yt-dlp](https://github.com/yt-dlp/yt-dlp). Paste a link, choose an export format, and follow individual audio and video segments in the same queue.

![Streamlet in light mode with a sample download](docs/en-light.png)

[Download for Windows x64](https://github.com/CuberLuo/Streamlet/releases/latest) · [Architecture review (Chinese)](docs/ARCHITECTURE.md)

## Get started

Use Windows 10 or 11 x64 with .NET Framework 4.8 and PowerShell 5.1 or newer. Run these commands from the repository root. The first build downloads the pinned yt-dlp and yt-dlp-ejs wheels from PyPI and checks their SHA-256 digests.

```powershell
.\build.ps1
.\dist\Streamlet-2.3.0-Lite.exe
```

Lite needs Python 3.11+. Install FFmpeg and ffprobe for merging and conversion. Some YouTube videos require a supported Node.js or Deno runtime. Add the tools to PATH or put them in `tools` next to the executable. Full bundles Python, FFmpeg, ffprobe and Node.js. See the [build and test guide](docs/BUILD.md) for both editions.

1. The default language is Simplified Chinese and the default theme is dark. Choose **设置 → 界面语言 → English** and click **保存设置** to switch immediately.
2. Paste one URL per line, up to 100. Choose **Analyze** to inspect one video or **Download** to start a batch. Use **Options** for subtitles, thumbnails and playlist selection.
3. Choose MP4, MKV, original video, MP3, M4A, WAV, FLAC or automatic audio. Open **Segments** to view bytes, speed and progress per segment.
4. Pause and resume when the source supports it. Streamlet can check samples of an old partial HTTP file before switching to parallel transfers. In Auto mode, small files and servers without byte range support use a single connection. Idle HTTP connections split the largest remaining range. The default HTTP limit is 16 per file, configurable up to 32. HLS and DASH follow their media manifests, with 8 parallel fragments by default and up to 16. The old shared setting of 4 migrates to these defaults.

Settings, links and history are stored locally in `%LOCALAPPDATA%\Streamlet`. Exit one edition before opening the other. Remove personal information from reports. Site titles and raw logs retain their original language.

Only download content you are allowed to save. Follow local laws and site terms. Streamlet's original code is [MIT licensed](LICENSE) © 2026 CuberLuo. [Third-party terms](THIRD_PARTY_NOTICES.md) apply to dependencies.

[Contributing](CONTRIBUTING.md) · [Changelog](CHANGELOG.md)
