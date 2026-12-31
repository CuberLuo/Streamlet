# Build and test Streamlet 2.4.1

Run the commands from the repository root on Windows 10 or 11 x64 with .NET Framework 4.8 and Windows PowerShell 5.1 or PowerShell 7. The build uses the C# 5 compiler and WPF assemblies in `%WINDIR%\Microsoft.NET\Framework64\v4.0.30319`. Visual Studio is optional.

## Build Lite

```powershell
.\build.ps1
.\dist\Streamlet-2.4.1-Lite.exe
```

The build downloads missing yt-dlp and yt-dlp-ejs wheels from PyPI. It checks both SHA-256 hashes on every build. For an offline build, put the exact wheels pinned in [build.ps1](../build.ps1) at `vendor\engine.whl` and `vendor\ejs.whl`, respectively. If a hash fails, verify the upstream version and replace the affected file.

To run Lite, install Python 3.11+ with its standard library. Keep `ffmpeg.exe` and `ffprobe.exe` together for media processing. Some sites also need a [supported Node.js or Deno release](https://github.com/yt-dlp/yt-dlp/wiki/EJS). Lite checks the `tools` folder beside the EXE, then PATH, and also checks registered Python installations. Restart Streamlet after installing tools.

## Run the tests

Install Python 3.11+ as `python` on PATH. The [Windows workflow](../.github/workflows/windows.yml) uses Python 3.13 on `windows-latest` for pull requests, pushes to `main` and manual runs. Reproduce it locally with these commands.

```powershell
.\build.ps1
.\scripts\test.ps1
```

The default suite checks that Domain, Contracts and Application compile without WPF or infrastructure. It tests shared translations, queue policies, session handling, settings migration, locked and damaged libraries, audio fallback, worker options, range transfers and resume behavior. Transfer tests use local HTTP servers and synthetic data.

| Additional check | Command | Requirements and results |
| --- | --- | --- |
| WPF | `.\scripts\test.ps1 -UI` | A Windows desktop session. Exercises the startup animation, skip controls, dialogs, themes and embedded worker in three languages. |
| Screenshots | `.\scripts\test.ps1 -Screenshots` | Includes WPF checks and saves PNGs under `dist\qa-<id>\ui`. |
| Media | `.\scripts\test.ps1 -Media` | Put FFmpeg with libx264 and AAC support and ffprobe on PATH. Checks metadata, eight export modes, subtitles and HLS events. |

Combine switches as needed. Both scripts accept `-OutDir` to change the default `dist` output directory. To run just the desktop checks, compile the files in `tests\desktop` and run the resulting console program.

```powershell
.\build.ps1 -Check .\tests\desktop\Interface.cs
.\dist\QA.exe --policy
```

Omit `--policy` to include WPF, or use `--screenshots` to capture the views. QA uses an isolated profile under the output directory.

## Package and test Full

Use the [reference Windows x64 distributions](../THIRD_PARTY_NOTICES.md) of Gyan FFmpeg 7.0.2 full shared and Node.js 24.9.0. Extract them into separate directories. The FFmpeg `bin` directory must contain both executables and the shared DLLs, with `LICENSE` and `README.txt` in its parent. Keep Node's `LICENSE` beside `node.exe`.

```powershell
python scripts\bundle.py --ffmpeg .\vendor\ffmpeg\bin --node .\vendor\node --out .\build\runtime.zip --python .\build\cpython.nupkg
.\build.ps1 -Runtime .\build\runtime.zip
.\scripts\test.ps1 -Runtime .\build\runtime.zip -UI
```

Adjust the input paths or omit `--ffmpeg` and `--node` to use PATH. The packager downloads CPython 3.13.12 x64 from NuGet if absent and verifies its SHA-256 hash. Verify the local Node.js and FFmpeg files yourself. The packager includes every DLL in the FFmpeg directory. When changing dependencies, update the component notices and the tools cache version in [RuntimeDeployment.cs](../src/Infrastructure/Runtime/RuntimeDeployment.cs).

`dist\Streamlet-2.4.1-Full.exe` extracts its private tools under `%LOCALAPPDATA%\Streamlet\runtime` on first launch. Use `-Runtime` with `-UI` or `-Screenshots` to test this bundle. The Python tests still use tools from PATH.
