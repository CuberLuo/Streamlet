# 拾流 v2.4.1 架构与代码审查

拾流由一个 WPF 桌面进程和按需启动的 Python 子进程组成。每次解析或下载都使用独立进程。桌面端管理队列和历史，Python 负责调用 yt-dlp、传输媒体和处理输出文件。

## 源码分层

`build.ps1` 将 C# 源码编入同一个可执行文件。以下目录按职责划分，核心层的依赖方向由单独编译检查。

| 目录 | 职责 |
| --- | --- |
| `src/Domain` | `Library` 和 `Profile` 保存任务列表与偏好，`NetworkSettings` 迁移和约束并发设置。`Media` 表示任务，`Transfer` 和 `Piece` 表示各条流及其分段。 |
| `src/Contracts` | `WorkerEvent.cs` 定义桌面端接收的 `WorkerEvent` 和媒体摘要 `MediaSummary`，分段数据复用 `Piece`。 |
| `src/Application` | `LinkParser` 和 `SettingsValidation` 校验输入。`DownloadQueue` 与 `QueuePolicy` 处理入队、去重、重试和调度。`DownloadSessions` 管理下载进程，`TransferProgress` 汇总分段事件。 |
| `src/Infrastructure` | `Runtime` 查找或部署工具，`Processes` 启动和停止子进程，`Storage` 管理快照和临时文件。`Serialization` 与 `Localization` 分别提供 JSON 读写和本地化支持。 |
| `src/Desktop` | `Program.cs` 启动窗口。`Shell`、`Pages`、`Dialogs`、`Downloads` 和 `Transfers` 分管窗口、页面、对话框、任务列表和传输详情。`Controls`、`Themes` 和 `Assets` 提供控件、主题与资源。 |
| `src/worker` | `worker.py` 分派任务，`media_probe.py` 提取媒体信息，`worker_options.py` 生成 yt-dlp 选项，`worker_events.py` 输出事件。`segments.py` 选择传输方式并观察分片进度。 |

启动时，`Shell` 读取本地快照并选择语言。`Engine.Init` 在 Lite 版调用 `ToolDiscovery` 查找工具，在 Full 版调用 `RuntimeDeployment` 部署内置工具。两个版本都将嵌入的 Python 脚本、wheel 和 `src/locales` 语言文件释放到本地运行目录。

### 启动动画

启动时读取独立的 `StartupAnimation` 偏好。启用动画且 Windows 允许时，`Shell` 在后台运行 `Engine.Init`。`Desktop/Startup/StartupScene.cs` 在主窗口内绘制箭头、涟漪及文字。引擎初始化结束后，图标沿弧线移动到侧栏实际位置。用户可以点击或按 Esc 跳过动画，初始化尚未结束时保留准备提示。动画完成或窗口关闭时，`Shell.Startup.cs` 移除临时图层并取消渲染与输入事件订阅。禁用动画或使用高对比度时沿用同步初始化流程。

## 任务生命周期

```mermaid
flowchart LR
    UI["Shell.Pump"] --> Policy["QueuePolicy.Next"]
    UI --> Sessions["DownloadSessions"]
    Sessions -->|IWorkerProcess| Runner["Runner"]
    Probe["Shell.AnalysisDialog.cs"] --> Runner
    Runner -->|stdin| Worker["worker.py"]
    Worker -->|stdout| Runner
    Runner -->|Dispatcher| UIThread["Shell 回调"]
```

1. **入队。** `DownloadQueue.Create` 复制当前导出选项。新增任务按链接、模式、画质和目录检查冲突。目录比较忽略大小写和末尾分隔符。跳过已完成任务前，还要核对字幕、封面、命名选项和输出文件是否存在。
2. **启动。** 列表把新任务放在最前面，`QueuePolicy.Next` 按入队顺序从 `wait` 中选取任务，最多同时运行 4 个。`DownloadQueue.Begin` 清空上次进度并标记为 `run`。`DownloadSessions` 为每个任务登记一个 `IWorkerProcess`，实际实现为 `Runner`。链接解析由窗口单独持有一个 `Runner`。
3. **停止与重试。** 暂停或取消时，先移除会话，再调用 `Stop`。`Runner` 尝试通过 Windows 作业对象停止进程组，无法使用时尝试直接终止 Python。继续或重试时，`TryResume` 重新检查冲突，通过后将任务放回 `wait`。会话只转发当前进程的回调，旧进程的迟到事件不会覆盖重试结果。关闭窗口时停止解析，将运行中和等待中的任务暂停并保存。
4. **完成。** 会话在完成回调前移除。下载进程以 0 退出且 `file` 事件报告的文件仍存在时，窗口将任务标记为 `done`，否则标记为 `fail`。随后 `Pump` 补充空闲槽位、保存快照并刷新列表。

## 子进程协议

`WorkerCommand.Encode` 在界面线程上读取任务和当前网络设置。后台线程启动 Python，向标准输入写入一行 UTF-8 JSON 后关闭输入。`Probe` 区分解析与下载，`Playlist` 仅在解析时生效。`HttpConnections` 与 `Fragments` 分别指定 HTTP 连接上限和清单分片并发数。

标准输出使用 JSON Lines，每行一个对象，以 `kind` 区分事件。`Runner` 跳过无法解析的行，通过 WPF Dispatcher 回传事件和退出结果。标准错误单独读取，保留最后一条非空行的前 450 个字符供失败诊断。

| `kind` | 数据及处理 |
| --- | --- |
| `meta`、`list` | 单项摘要及可选高度 `heights`，或播放列表 `items` 与截断标志 `more`。解析成功还需退出码为 0。 |
| `start`、`progress`、`stage` | 设置媒体信息，更新字节数、速度和剩余时间，或切换到校验、合并等阶段。 |
| `segments`、`parts` | 前者用 `group` 标识一条流，给出 `track`、`method`、`count` 等信息。后者只发送变化的分段。`TransferProgress` 按 `group` 和从 1 开始的 `index` 更新记录。 |
| `warn`、`error`、`file` | 用 `text` 报告警告或错误。输出文件检查通过后，用 `path`、`size` 和 `height` 报告结果。 |

## 传输与断点

HTTP 动态分段参考 [IDM 公开的分段规则](https://www.internetdownloadmanager.com/support/segmentation.html)。阈值、重试策略和缓存布局由拾流自行选择。HLS 和 DASH 交由 yt-dlp 按清单下载，默认并发 8，最高 16。原生下载器的 HTTP 子请求与分片共用同一重试次数上限。首次失败后最多自动重试三次。仍失败时保留断点并停止任务。

- **探测与校验。** `range_http.py` 请求首字节，检查 206、`Content-Range` 和响应内容。自动模式下，文件小于 1 MiB 或服务器不支持分段时使用单连接。强制分段模式允许小文件，但遇到不支持 Range 的服务器会报错。分段开始后，若发现区间或资源版本不符，停止并保留断点。
- **分配。** `range_plan.py` 用半开区间记录覆盖范围。优先对半拆分最大的缺口，通常每半至少 512 KiB。空闲线程先接手相邻待下载区间，再取其他缺口，最后分担剩余量最大的活动区间。已预留给读取操作的字节不参加拆分，每轮最多额外切分 512 次。
- **传输。** `range_transfer.py` 协调线程、限速与重试。每个文件默认最多 16 个 HTTP 连接，最高 32。各线程可复用已读完响应的直连 HTTP/1.1 连接。代理、重定向或依赖站点状态的请求交由 yt-dlp。分段请求遇到 429 或 503 时降低并发并退避，每段首次请求失败后最多再试三次，`Retry-After` 超过 60 秒时停止本次任务。
- **续传与合并。** `range_cache.py` 从 `r<起始偏移>.part` 的文件名和长度恢复区间，兼容 v2.0–2.2 固定块。旧单连接 `.part` 经抽样比对后可复用，抽样无法验证全部字节。合并时检查区间覆盖、文件大小和源文件快照。确认目标不存在后将 `joining.tmp` 重命名为目标文件，随后清理断点。

## 本地存储与清理

- `LibraryStore` 将设置和历史写入 `%LOCALAPPDATA%\Streamlet\library-v2.json`。保存时先写同目录下的唯一临时文件，再替换或移入目标路径。仅当当前快照不存在时才尝试迁移 `library.json`。读取时将 `run` 和 `wait` 恢复为 `pause`。遇到可识别的损坏快照，先成功备份为 `.bak` 才启用空库。访问失败会向上报告。
- `TemporaryFiles` 只扫描本地固定磁盘上指定目录的直接子项，跳过无法识别的文件和含陌生内容的分段目录。用户勾选并确认后，逐项复查目录占用、重解析点和文件信息。发生变化的项目跳过，符合条件的项目交给 Windows 移入回收站。

## 验证与维护边界

在仓库根目录运行 `./scripts/test.ps1`。脚本先依次编译 `Domain`、`Domain + Contracts`、`Domain + Contracts + Application`，检查核心代码能否脱离 WPF 和基础设施编译。随后运行语言、桌面逻辑和 Python 下载测试。`tests/desktop/SessionTests.cs` 使用模拟进程覆盖停止后重试、迟到回调、启动失败和完成回调中重新启动。WPF 与媒体测试分别使用 `-UI` 和 `-Media`，详见[构建与测试](BUILD.md)。

- **窗口耦合。** 多个界面目录中的 `partial class Shell` 仍共享窗口状态。窗口负责部分任务状态转换、刷新卡片和同步保存快照。长队列下需关注界面线程耗时。
- **上游兼容性。** `segments.py` 依赖 yt-dlp 内部下载方法。升级时应复核 HTTP、HLS、DASH 和多轨合并。
- **并发范围。** HTTP 连接上限按文件计算。多个任务访问同一主机时没有共享的站点级上限。
