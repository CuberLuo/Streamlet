# Changelog

## 2.4.5

- 任务详情中的复制图标移入来源链接框右侧。

## 2.4.4

- 任务详情将复制链接移到来源链接旁的图标，移除重新填写和底部关闭按钮。
- 解析结果移除返回按钮，设置页移除 yt-dlp 发布页入口。
- 侧边栏在 Streamlet 名称旁显示版本号，设置页的语言标签垂直居中。

## 2.4.3

- HTTP、HLS 和 DASH 分片首次下载失败后最多自动重试 3 次。仍失败时保留断点，并将任务标记为失败。

## 2.4.2

- 深浅色主题切换使用圆形展开。设置页移除了主题过渡方式选项。
- 设置页自动保存修改。限速和代理地址在输入结束时校验，错误会显示在对应字段下。
- 「清理临时文件」更名为「清理缓存」，可预览和选择要移入回收站的下载断点和分片。

## 2.4.1

[GitHub Release](https://github.com/CuberLuo/Streamlet/releases/tag/v2.4.1) · [动画预览 / Preview](https://github.com/CuberLuo/Streamlet/releases/download/v2.4.1/Streamlet-2.4.1-Startup.mp4)

- 新增深浅主题启动动画。播放时在后台准备下载引擎，点击或按 Esc 即可跳过动画。在「设置 → 外观与存储」可单独关闭。关闭 Windows 动画或启用高对比度时自动跳过。
- Added a startup animation for both themes while the engine initializes in the background. Click or press Esc to skip. Turn it off under Settings → Appearance and storage. Windows high contrast and disabled animations are respected.
- 新增深淺主題啟動動畫。播放時會在背景準備下載引擎，點按或按 Esc 即可略過動畫。在「設定 → 外觀與儲存」可單獨關閉。關閉 Windows 動畫或啟用高對比時會自動略過。

## 2.4.0

[GitHub Release](https://github.com/CuberLuo/Streamlet/releases/tag/v2.4.0) · [架构与代码审查](docs/ARCHITECTURE.md) · [Build and test](docs/BUILD.md)

### 简体中文

- 每次下载都有独立的会话。暂停、重试或完成后，程序会忽略旧进程延迟发来的进度和完成通知。
- 保存配置和下载记录时，先写入临时文件，再替换 `library-v2.json`。检测到记录文件损坏时，先备份原文件，再创建空记录。
- 将 C# 代码分为领域模型、消息契约、应用逻辑、基础设施和 WPF 界面五层。将 Python 下载进程中的媒体解析、选项配置和事件上报拆分为独立模块。
- 新增核心层编译检查，以及下载会话、队列、输入校验、临时文件扫描和 Python 选项与事件的回归测试。运行 [`.\scripts\test.ps1`](scripts/test.ps1) 即可执行。

### English

- Each download has its own session. Streamlet ignores late progress and completion callbacks from a previous process after a pause, retry or completion.
- Streamlet writes settings and download history to a temporary file before replacing `library-v2.json`. If it detects a damaged library, it backs up the file before starting with an empty library.
- Organized the C# code into domain models, message contracts, application logic, infrastructure and the WPF interface. Split media inspection, option handling and event reporting into separate Python worker modules.
- Added compilation checks for the core layers and regression tests for download sessions, queues, input validation, temporary file scans, and Python worker options and events. Run [`.\scripts\test.ps1`](scripts/test.ps1) to execute these checks.

### 繁體中文

- 每次下載都有獨立的工作階段。暫停、重試或完成後，程式會忽略舊程序延遲送達的進度和完成通知。
- 儲存設定和下載記錄時，先寫入暫存檔，再取代 `library-v2.json`。偵測到記錄檔損毀時，先備份原檔，再建立空白記錄。
- 將 C# 程式碼分為領域模型、訊息契約、應用程式邏輯、基礎設施和 WPF 介面五層。將 Python 下載程序中的媒體解析、選項設定和事件回報拆分為獨立模組。
- 新增核心層編譯檢查，以及下載工作階段、佇列、輸入驗證、暫存檔掃描和 Python 選項與事件的回歸測試。執行 [`.\scripts\test.ps1`](scripts/test.ps1) 即可進行檢查。

## 2.3.0

- Added dynamic HTTP range splitting, connection reuse on compatible direct links and concurrency backoff for busy servers.
- Split the old shared setting into HTTP connections (16 by default, up to 32) and HLS/DASH concurrency (8 by default, up to 16). Upgrading from 4 applies the new defaults.
- Slimmed the scrollbar grip to 4 device-independent pixels, expanding to 6 on hover or drag. Kept the larger pointer target.
- Added byte-proportional HTTP progress, live connection counts and compatibility with legacy fixed-block caches.
- Separated queue policy, storage, runtime, worker supervision and HTTP scheduling. Added [architecture notes](docs/ARCHITECTURE.md) and regression tests.

## 2.2.0

- Added Simplified Chinese, Traditional Chinese and English for the interface and worker messages. Simplified Chinese is the default. The selection applies when settings are saved.
- Removed custom application shortcuts, TXT file import and its drag-and-drop handler. Multi-line paste remains available.
- Simplified Help & About to show the author, version, data folder and frequently asked questions. Third-party notices are in the repository.
- Added translated guides, a Windows build workflow, locale checks and regression tests for the desktop interface and transfers.

## 2.1.0

- Added sample checks for resuming an existing HTTP partial file in parallel and an optional strict range mode.
- Added a circular theme transition with a reduced-motion fallback.

## 2.0.0

- Added segment details, dark and light themes, and separate Lite and Full editions.
