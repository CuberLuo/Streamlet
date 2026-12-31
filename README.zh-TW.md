# 拾流 Streamlet

[简体中文](README.md) · [English](README.en.md) · **繁體中文**

以 [yt-dlp](https://github.com/yt-dlp/yt-dlp) 為基礎的 Windows 桌面下載工具。在同一個視窗貼上連結、選擇格式，並分別檢視影片與音訊的分片進度。

![深色主題下的範例下載工作](docs/zh-TW-segments.png)

[下載 Windows x64 最新版](https://github.com/CuberLuo/Streamlet/releases/latest) · [架構與程式碼檢閱](docs/ARCHITECTURE.md)

## 開始使用

需要 Windows 10 或 11 x64、.NET Framework 4.8 與 PowerShell 5.1 以上版本。在專案根目錄執行下列指令。首次建置時，程式會從 PyPI 下載指定版本的 yt-dlp 和 yt-dlp-ejs，並核對 SHA-256。

```powershell
.\build.ps1
.\dist\Streamlet-2.3.0-Lite.exe
```

輕量版需要 Python 3.11 以上版本。合併與轉檔需要 FFmpeg 和 ffprobe。部分 YouTube 影片需要支援的 Node.js 或 Deno 版本。請將工具放在 EXE 旁的 `tools` 資料夾或加入 PATH。全內建版已包含 Python、Node.js、FFmpeg 和 ffprobe。詳見[建置與測試指南](docs/BUILD.md)。

1. 首次啟動預設為簡體中文及深色模式。前往 **设置 → 界面语言**，選擇 **繁體中文**，按下 **保存设置** 即可切換。
2. 每行貼上一個連結，每批最多 100 個。按 **解析連結** 查看畫質，或按 **開始下載**。在 **更多選項** 可選擇字幕、封面與播放清單項目。
3. 支援 MP4、MKV、原格式影片、MP3、M4A、WAV、FLAC 及自動選擇的音訊格式。按 **分片詳情** 即可查看每段的進度、大小及速度。
4. 暫停後可在來源支援時續傳。舊的 HTTP 下載檔會先抽樣比對，再接續平行下載。自動模式下，小檔案及不支援分段的伺服器會使用單一連線。閒置連線會對半分擔剩餘量最大的區間。每個檔案預設最多 16 個 HTTP 連線，可調至 32。HLS 與 DASH 按照媒體清單下載，預設並行數為 8，最高 16。舊版並行數 4 會移轉為上述預設值。

設定、連結與下載記錄儲存在 `%LOCALAPPDATA%\Streamlet`。切換版本前請先關閉目前的程式。回報問題前請移除個人資訊。網站標題和原始記錄會保留原文。

請遵守當地法律及網站條款，只下載你有權儲存的內容。Streamlet 原創程式碼採用 [MIT 授權條款](LICENSE) © 2026 CuberLuo。相依套件各自遵循[第三方授權條款](THIRD_PARTY_NOTICES.md)。

[貢獻指南](CONTRIBUTING.md) · [版本記錄](CHANGELOG.md)
