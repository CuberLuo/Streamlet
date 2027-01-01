# Streamlet

[简体中文](README.md) · **English** · [繁體中文](README.zh-TW.md)

Streamlet is a native Windows desktop downloader built on [yt-dlp](https://github.com/yt-dlp/yt-dlp). Paste a link, choose an export format, and follow individual audio and video segments in the same queue.

![Streamlet in light mode with a sample download](docs/en-light.png)

## Download v2.4.1

Both editions require Windows 10 or 11 x64 and .NET Framework 4.8.

| Download | Requirements |
| --- | --- |
| [Full](https://github.com/CuberLuo/Streamlet/releases/download/v2.4.1/Streamlet-2.4.1-Full.exe) | Includes Python, Node.js, FFmpeg and ffprobe. Streamlet unpacks them into its local data folder on first launch. |
| [Lite](https://github.com/CuberLuo/Streamlet/releases/download/v2.4.1/Streamlet-2.4.1-Lite.exe) | Requires Python 3.11+. Install FFmpeg and ffprobe for merging, conversion and audio export. Some videos also require a compatible Node.js or Deno runtime. Add the tools to PATH or put them in `tools` next to the executable. |

**v2.4.1** adds a [startup animation](https://github.com/CuberLuo/Streamlet/releases/download/v2.4.1/Streamlet-2.4.1-Startup.mp4). Click or press Esc to skip. To turn it off, clear **Enable** under **Settings → Appearance and storage → Startup animation**. Version 2.4.1 requires **Save settings**. Starting in v2.4.2, changes save automatically.

[v2.4.1 release](https://github.com/CuberLuo/Streamlet/releases/tag/v2.4.1) · [Latest release](https://github.com/CuberLuo/Streamlet/releases/latest) · [Changelog](CHANGELOG.md)

## Get started

1. Run the downloaded executable. The default language is Simplified Chinese and the default theme is dark. Choose **设置 → 界面语言 → English**. Starting in v2.4.2, language changes apply and save automatically.
2. Paste one URL per line, up to 100. Choose **Analyze** to inspect one video or **Download** to start a batch. Use **Options** for subtitles, thumbnails and playlist selection.
3. Choose MP4, MKV, original video, MP3, M4A, WAV, FLAC or automatic audio. Open **Segments** to view bytes, speed and progress per segment.
4. Pause and resume when the source supports it. Streamlet can check samples of an old partial HTTP file before switching to parallel transfers. In Auto mode, small files and servers without byte range support use a single connection. Idle HTTP connections split the largest remaining range. The default HTTP limit is 16 per file, configurable up to 32. HLS and DASH follow their media manifests, with 8 parallel fragments by default and up to 16. The old shared setting of 4 migrates to these defaults.

## Build and test

Run these commands from the repository root in PowerShell 5.1 or later to build and start Lite. The first build downloads the pinned yt-dlp and yt-dlp-ejs wheels from PyPI and checks their SHA-256 digests.

```powershell
.\build.ps1
.\dist\Streamlet-2.4.5-Lite.exe
```

The core logic is separate from the WPF interface, process management and file storage. The Python worker now uses separate modules for media inspection, options and event reporting. With Python 3.11+ on PATH, run [`.\scripts\test.ps1`](scripts/test.ps1) to check layer dependencies and run regression tests for download sessions, queue handling and transfers.

[Build and test guide](docs/BUILD.md) · [Architecture review (Chinese)](docs/ARCHITECTURE.md) · [Contributing](CONTRIBUTING.md)

## Data and licensing

Settings, links and history are stored locally in `%LOCALAPPDATA%\Streamlet`. Exit one edition before opening the other. Remove personal information from reports. Site titles and raw logs retain their original language.

Only download content you are allowed to save. Follow local laws and site terms. Streamlet's original code is [MIT licensed](LICENSE) © 2026 CuberLuo. [Third-party terms](THIRD_PARTY_NOTICES.md) apply to dependencies.
