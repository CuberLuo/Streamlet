# 拾流 Streamlet

**简体中文** · [English](README.en.md) · [繁體中文](README.zh-TW.md)

基于 [yt-dlp](https://github.com/yt-dlp/yt-dlp) 的 Windows 桌面下载工具。粘贴链接，选好格式，在一个窗口里查看视频和音频各自的下载进度。

![深色主题下的分片下载进度，使用示例任务](docs/zh-CN-segments.png)

## 下载 v2.4.1

适用于 Windows 10 或 11 x64，需要 .NET Framework 4.8。

| 下载 | 运行条件 |
| --- | --- |
| [Full 全内置版](https://github.com/CuberLuo/Streamlet/releases/download/v2.4.1/Streamlet-2.4.1-Full.exe) | 内置 Python、Node.js、FFmpeg 和 ffprobe。首次启动时会将运行环境解压到本地数据目录。 |
| [Lite 轻量版](https://github.com/CuberLuo/Streamlet/releases/download/v2.4.1/Streamlet-2.4.1-Lite.exe) | 需要 Python 3.11+。合并、转码和音频导出需要 FFmpeg 与 ffprobe。部分内容还需要兼容的 Node.js 或 Deno。可将工具放在 EXE 同级的 `tools` 目录或加入 PATH。 |

**v2.4.1** 新增[启动动画（预览）](https://github.com/CuberLuo/Streamlet/releases/download/v2.4.1/Streamlet-2.4.1-Startup.mp4)。点击窗口或按 Esc 可跳过。想直接进入主界面，可在 **设置 → 外观与存储 → 启动动画** 取消勾选「启用」。v2.4.1 需要点击「保存设置」，v2.4.2 起会自动保存。

[v2.4.1 发布页](https://github.com/CuberLuo/Streamlet/releases/tag/v2.4.1) · [最新版](https://github.com/CuberLuo/Streamlet/releases/latest) · [更新记录](CHANGELOG.md)

## 使用

1. 运行下载的 EXE。首次打开默认为简体中文和深色模式。
2. 粘贴你有权保存的公开视频链接。点击 **解析链接** 查看可用画质，或直接点击 **开始下载**。批量下载时每行一个链接，每批最多 100 条。
3. 点击进度条展开 **分片详情**，查看每段的已下载字节数、进度和速度。存在多条流时，可以切换查看音视频轨道。
4. 在 **设置 → 界面语言** 选择简体中文、繁體中文或 English。v2.4.2 起，修改后自动生效并保存。网站标题和原始日志保留原文。

## 下载与续传

- 公开链接能否下载取决于 yt-dlp 的解析结果、站点规则、网络环境和可用格式。
- 可导出 MP4、MKV、原格式视频，以及 MP3、M4A、WAV、FLAC 或自动选择的音频。更多选项中可选字幕、封面和播放列表项目。
- 支持 1–4 个任务同时下载。HTTP 直链默认每个文件最多 16 个连接，可选 1–32。空闲连接会接手等待中的区间，或对半分担最大的剩余区间。进度条按每段字节数绘制。
- 自动模式下，小于 1 MiB 的文件和不支持 Range 的服务器使用单连接。HLS、DASH 按媒体清单下载，默认并发 8，最高 16。
- 升级时，旧版的并发值 4 会迁移为上述两个默认值。其他有效旧值会分别沿用。
- 暂停或退出会保留临时数据。继续下载时会重新解析链接。旧 HTTP 断点通过抽样比对后可以转为并行下载，发现不一致时会保留原文件并停止。
- **设置 → 外观与存储 → 清理缓存** 可预览并将选中的临时文件移入回收站。移除历史记录会保留磁盘文件。

## 从源码构建与测试

在项目根目录使用 PowerShell 5.1 或更高版本构建并启动 Lite。首次构建会从 PyPI 下载锁定版本的 yt-dlp 与 yt-dlp-ejs，校验 SHA-256 后嵌入程序。

```powershell
.\build.ps1
.\dist\Streamlet-2.4.5-Lite.exe
```

拾流将核心逻辑与 WPF 界面、进程管理和文件存储分层。Python 下载进程也将媒体解析、选项配置和事件上报拆分为独立模块。将 Python 3.11+ 加入 PATH 后，运行 [`.\scripts\test.ps1`](scripts/test.ps1) 检查各层依赖，并执行下载会话、队列和传输等回归测试。

[完整构建与测试步骤](docs/BUILD.md) · [架构与代码审查](docs/ARCHITECTURE.md) · [贡献指南](CONTRIBUTING.md)

## 数据与许可

两个版本共用 `%LOCALAPPDATA%\Streamlet` 下的配置、任务链接和历史记录。切换版本前请退出当前窗口。程序不会读取浏览器登录信息。提交问题时请先移除私人链接和本机路径。

请遵守当地法律和站点条款，仅下载你有权保存的内容。Streamlet 的原创代码采用 [MIT 许可证](LICENSE) © 2026 CuberLuo。依赖项各自遵循[第三方许可](THIRD_PARTY_NOTICES.md)。
