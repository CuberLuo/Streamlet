# Contributing

欢迎用简体中文、繁體中文或 English 提交问题与改进建议。请提供可复现的步骤，并隐去私人链接、代理信息、令牌和本机路径。

1. Fork the repository and create a focused branch from `main`. Follow the [Windows build guide](docs/BUILD.md).
2. Add regression tests under `tests/desktop/` or `tests/worker/`. Run `.\build.ps1` and `.\scripts\test.ps1` from the repository root.
3. For UI changes, run `.\scripts\test.ps1 -Screenshots` and check both themes and all three languages at the minimum window size. For media changes, add `-Media`.
4. Describe your change, the editions tested and the results in the pull request. Include redacted screenshots for layout changes. Keep build outputs, downloaded dependencies, local history and personal media out of commits.

## Where to make changes

Use C# 5 syntax. Follow [`.clang-format`](.clang-format) for Microsoft style, four-space indentation including namespace contents, and a 120-column limit.

- Keep models in `src/Domain/`, worker events in `src/Contracts/` and queue, session and progress logic in `src/Application/`. These layers must compile without WPF or infrastructure. Keep live process handles out of saved models.
- Put process management, tool discovery, storage and localization in `src/Infrastructure/`. Update both sides of the JSON Lines protocol when changing worker requests or events.
- Keep WPF code in `src/Desktop/`. Name partial window files `Shell.<Responsibility>.cs`. Use `Downloads/` for task controls and `Transfers/` for progress views. The palette, toggle and transition live in [`src/Desktop/Themes/`](src/Desktop/Themes/). Edit shared styles in [Theme.xaml](src/Desktop/Assets/Theme.xaml).
- Put Python modules directly in `src/worker/` so the build embeds them. Recheck HTTP, HLS and DASH hooks when upgrading yt-dlp. See the [architecture guide](docs/ARCHITECTURE.md) for the transfer logic.

## Translating

Add a descriptive key to all three UTF-8 files under `src/locales/`. Keep positional placeholders such as `{0}` consistent. Use `Locale.Text` for C# and `tr` for Python. Store state, track identifiers and output naming rules independently of translated labels. The fallback locale is `zh-CN`.

Run `python -X utf8 tests/locales_test.py` to check keys, placeholders and fallback behavior.

Contributions to the project are provided under the [MIT license](LICENSE).
