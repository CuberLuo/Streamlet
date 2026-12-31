# Contributing

欢迎用简体中文、繁體中文或 English 提交问题与改进建议。请提供可复现的步骤，并隐去私人链接、代理信息、令牌和本机路径。

1. Fork the repository and create a focused branch from `main`.
2. Follow the [Windows build guide](docs/BUILD.md). Keep generated binaries, downloaded components, local history and personal media out of commits.
3. Add a regression test for behavior changes. Run the locale and transfer tests and check both themes for UI changes.
4. Explain the change and how you verified it in the pull request. Include redacted screenshots for layout changes.

## Project layout

- `src/UI.cs`, `Screens.cs`, `Design.cs` and `Theme.xaml` define the shell, settings, dialogs and themes.
- `src/Jobs.cs`, `Transfers.cs` and `Cleanup.cs` handle queue actions, segment progress and temporary data.
- `src/Engine.cs` locates the runtime. `LibraryStore.cs` persists the queue, `QueuePolicy.cs` handles scheduling decisions and `Runner.cs` starts a separate worker per task.
- `src/worker.py` communicates with WPF over JSON lines. `segments.py` observes HLS/DASH fragments and dispatches HTTP downloads. See the [architecture review](docs/ARCHITECTURE.md) for the range planner, transport and cache. Recheck those hooks whenever upgrading yt-dlp.
- `src/Locale.cs` and `src/localize.py` read the same JSON catalogs.

## Translating

Add a descriptive key to all three UTF-8 files under `src/locales/`. Keep positional placeholders such as `{0}` consistent. Use `Locale.Text` for C# and `tr` for Python. Store state, track identifiers and output naming rules independently of translated labels. The fallback locale is `zh-CN`.

Run `python -X utf8 tests/locales_test.py` and verify the affected screens in all three languages. Please keep translations concise enough for the minimum window size.

Contributions to the project are provided under the [MIT license](LICENSE).
