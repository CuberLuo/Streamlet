# Third-party notices

The [MIT license](LICENSE) covers Streamlet's original source. Dependencies retain their own licenses. The source tree excludes downloaded wheels and runtime binaries.

| Component | Reference version | Use and licensing |
| --- | --- | --- |
| [yt-dlp](https://github.com/yt-dlp/yt-dlp) | [2026.12.12](https://pypi.org/project/yt-dlp/2026.12.12/) | Python API and downloaders. The wheel includes the Unlicense and upstream notices. |
| [yt-dlp-ejs](https://github.com/yt-dlp/ejs) | [0.9.0](https://pypi.org/project/yt-dlp-ejs/0.9.0/) | JavaScript support. Its metadata declares Unlicense AND MIT AND ISC. |
| [CPython](https://www.python.org/downloads/release/python-31312/) | [3.13.12 x64](https://www.nuget.org/packages/python/3.13.12) | Private Full runtime. Python Software Foundation License and bundled third-party terms. |
| [Node.js](https://nodejs.org/dist/v24.9.0/) | 24.9.0 x64 | JavaScript runtime for Full. MIT and additional terms in the distribution's LICENSE. |
| [FFmpeg and ffprobe](https://ffmpeg.org/) | [Gyan full shared 7.0.2](https://www.gyan.dev/ffmpeg/builds/) | Separate executables and shared libraries in Full. The reference distribution includes GPL v3. See the [upstream source](https://ffmpeg.org/releases/ffmpeg-7.0.2.tar.xz) and [licensing guidance](https://ffmpeg.org/legal.html). |
| [.NET Framework](https://dotnet.microsoft.com/en-us/download/dotnet-framework/net48) | 4.8 | Windows system dependency under Microsoft's terms. |

The build embeds the original wheel files. Their `.dist-info/licenses/` directories can be read with a ZIP tool. Full also ships the Python, FFmpeg and Node.js license files in the runtime package, preserved on extraction.

Before distributing a binary, review all included components, notices and corresponding source obligations for the exact builds you ship. A link to the generic FFmpeg source alone may not cover a third-party build's patches, configuration and linked libraries.

## Design credits

The theme animation was inspired by [CuberLuo/toggleTheme](https://github.com/CuberLuo/toggleTheme). See the [WPF theme transition](src/Desktop/Themes/Shell.ThemeTransition.cs) for Streamlet's implementation. [Clash Verge Rev](https://github.com/clash-verge-rev/clash-verge-rev) was a visual reference for the desktop navigation.
