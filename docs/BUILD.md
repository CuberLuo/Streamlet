# Build and test Streamlet

Use a Windows x64 machine with .NET Framework 4.8 and Windows PowerShell 5.1 or PowerShell 7. Run commands from the checkout root. The build calls the .NET Framework C# compiler and WPF assemblies in `%WINDIR%\Microsoft.NET\Framework64\v4.0.30319`. It does not require Visual Studio.

## Lite

```powershell
.\build.ps1
```

The output is `dist\Streamlet-2.3.0-Lite.exe`. The first build needs network access to PyPI. The script caches two versioned wheels as `src\engine.whl` and `src\ejs.whl`. It checks the SHA-256 digest of each cached or downloaded file on every build. For an offline build, copy the matching wheels into these locations first. If verification fails, check the package against the pinned upstream version before replacing the cached file.

Lite uses Python 3.11+ and searches the adjacent `tools` folder and PATH. It also checks registered Python installations. Use a complete Python installation that includes its standard library. FFmpeg and ffprobe must be in the same folder. For sites requiring JavaScript, install a [runtime supported by yt-dlp](https://github.com/yt-dlp/yt-dlp/wiki/EJS). Restart Streamlet to refresh tool detection.

## Full

The reference build uses a CPython 3.13.12 x64 package from NuGet, the Gyan FFmpeg 7.0.2 full shared Windows x64 distribution and Node.js 24.9.0 x64. See [dependencies and licenses](../THIRD_PARTY_NOTICES.md) for upstream sources.

1. Install Python 3.11+ on the build machine.
2. Extract the trusted Windows distributions into separate folders. Point `--ffmpeg` to the folder containing `ffmpeg.exe`, `ffprobe.exe` and the shared DLLs. Its parent must contain `LICENSE` and `README.txt`. Point `--node` to the folder containing `node.exe` and `LICENSE`.
3. Adjust the paths below. If both tools are on PATH, the explicit path options are optional.

```powershell
python scripts\bundle.py --ffmpeg .\vendor\ffmpeg\bin --node .\vendor\node --out .\build\runtime.zip --python .\build\cpython.nupkg
.\build.ps1 -Runtime .\build\runtime.zip
```

The packaging script downloads the pinned CPython package if absent and verifies its SHA-256 digest. It uses local Node.js and FFmpeg files as supplied, including every DLL in the FFmpeg directory. Verify those downloads and keep their directories clean. Update the component notice and runtime cache version if changing these dependencies.

The output is `dist\Streamlet-2.3.0-Full.exe`. The first launch extracts its private runtime under `%LOCALAPPDATA%\Streamlet\runtime`. The program uses the Windows .NET Framework and runs without administrator privileges.

## Verification

Run the Lite build first to populate the wheel cache. The transfer tests start local HTTP servers and use synthetic data. The smoke test also needs FFmpeg with libx264, AAC and ffprobe on PATH.

```powershell
python -X utf8 tests\locales_test.py
python -X utf8 tests\ranges_test.py
python -X utf8 tests\resume_test.py
python -X utf8 tests\smoke_test.py
.\build.ps1 -Check .\tests\Interface.cs
.\dist\QA.exe
```

Pass `-Runtime .\build\runtime.zip` alongside `-Check` to exercise the bundled runtime. Run the WPF checks in a Windows desktop session. `QA.exe --screenshots` also renders sample tasks. The test profile and optional PNGs are written to a new `dist\qa-<id>` directory. They can be removed after the run.

| Check | Coverage |
| --- | --- |
| `locales_test.py` | Duplicate keys, missing translations, placeholder parity, default language and fallback |
| `ranges_test.py` | Adaptive allocation, offset coverage, older caches, HTTP/1.1 reuse, throttling and changed resources |
| `resume_test.py` | HTTP ranges, partial file reuse, mismatched data, strict mode, single-connection fallback and restart in another language |
| `smoke_test.py` | Metadata, eight export modes, subtitle conversion and HLS segment events |
| `Interface.cs` | Queue and settings migration (`--policy` for headless checks), real WPF controls, saving languages, navigation, batch paste, theme changes, dialogs and the embedded worker |
