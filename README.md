# AeroEpubViewer
An Epub Viewer on Windows. Using C#, CEFSharp.

## Features
+ ```page-progress-direction``` value ```rtl``` (vertical text).
+ EPUB2 ncx table of content / EPUB3 nav toc.
+ Scroll Mode(arrow key, touch drag, mouse wheel).
+ Popup-footnote.
+ Font size control.
+ Detect locale from book.
+ Theme(Default, Warm, Dark). Image will be processed to fit background when select Warm.
+ Draggable scrollbar for whole book.
+ BookInfo
+ Have a quick view of all images.
+ Search
+ Kindle KFX (`.kfx` / `.kfx-zip` / `.kfxzip`); requires a separately provided `kfx2epub` placed in the `Kfx2Epub` folder (framework-dependent, needs .NET Desktop Runtime 8 or later). This tool is not bundled. Set `Kfx2EpubPath` in `UserSettings\general.txt` to use another location.
+ Yomitan dictionary lookup. Select text to look up, or right-click and choose **Look up**. Dictionaries are Yomitan/Yomichan term dictionaries (`*.zip` containing `index.json` and `term_bank_*.json`) placed in the `dict` folder next to the executable. Set `DictPath` in `UserSettings\general.txt` for another folder, and `DictSelection, false` to disable automatic lookup on selection.
+ Local sentence translation through a llama.cpp OpenAI-compatible API. Start `llama-server` yourself (for example Sakura 14B on `http://127.0.0.1:8080`), then select text and right-click **Translate**, or use the button at the bottom of the dictionary panel. Configure `TranslateApiUrl`, `TranslateModel`, `TranslateSystem`, `TranslateUserTemplate`, and `TranslateSelection` in `UserSettings\general.txt`.
## 功能
+ 支持```page-progress-direction```值```rtl``` (直排)
+ 支持EPUB2/EPUB3目录(点左上角打开目录)
+ 浏览方式为无缝滚动浏览（方向键，触屏拖拽，鼠标滚轮）
+ 弹出式脚注
+ 字号调整
+ 按照书调整语言设置（主要是字体）
+ 主题（默认，暖色，黑色）。选择暖色主题时，图片会被处理以符合背景。
+ 可拖拽的全书进度条
+ 书籍信息
+ 速览插图
+ 搜索
+ 支援 Kindle KFX（`.kfx` / `.kfx-zip` / `.kfxzip`）；需自行取得 `kfx2epub` 並放到 `Kfx2Epub` 資料夾（framework-dependent 版，需要 .NET Desktop Runtime 8 以上）。本程式不內附此工具。若放在其他位置，請在 `UserSettings\general.txt` 設定 `Kfx2EpubPath`。
+ 支援 Yomitan 字典查詢：選取文字即查，或在右鍵選單選「查字典」。字典為 Yomitan／Yomichan 詞條字典（`*.zip`，內含 `index.json` 與 `term_bank_*.json`），放在程式目錄下的 `dict` 資料夾。也可在 `UserSettings\general.txt` 以 `DictPath` 指定其他資料夾；`DictSelection, false` 可關閉選字自動查詢。
+ 本地單句翻譯：透過使用者自行啟動的 llama.cpp（OpenAI 相容 API）。選取文字後按右鍵「翻譯」，或使用字典面板底部的「翻譯」按鈕。在 `UserSettings\general.txt` 設定 `TranslateApiUrl`（預設 `http://127.0.0.1:8080`）、`TranslateModel`、`TranslateSystem`、`TranslateUserTemplate`、`TranslateSelection`。

## 细节
### 搜索
快捷键：`Ctrl+F` 打开搜索页面，可以直接输入关键词；`Enter`搜索；出现搜索结果后，`↓↑`选择结果，也可以重新聚焦到搜索框，`Enter`跳转结果。
已经访问过的搜索结果会被标记。
### 复制文本
剪贴板中将存在两种格式：HTML和文本。
对于带注音（即ruby、rt标签）的内容，需要纯文本的时候（例如粘贴至记事本）将不带注音，需要富文本时（例如粘贴至Word文档）含有注音。
只复制注音时将在纯文本中保留。
### 字典
將 Yomitan／Yomichan 格式的詞條字典 zip 放到程式目錄的 `dict\`，啟動後會在背景建立索引（首次約十餘秒），之後快取於 `Cache\dict\`。
- 選取文字後自動查詢；可在 `UserSettings\general.txt` 設 `DictSelection, false` 關閉。
- 也可在選取文字後按右鍵選「查字典」。
- 字典面板內可用滑鼠滾輪捲動釋義；按 `Esc` 或右上角 `×` 關閉。
- 面板會自動避開畫面邊緣，下方空間不足時改顯示在選取位置上方。
### 翻譯
本程式不啟動、不打包 llama.cpp，也不下載模型。請先自行啟動 `llama-server`（例如 Sakura 14B，`--host 127.0.0.1 --port 8080`）。
- 右鍵選單「翻譯」，或字典面板底部的「翻譯」按鈕。
- `TranslateSelection, true` 可改成選字即翻譯（此時不自動查字典）。
- `TranslateSystem` 與 `TranslateUserTemplate` 可自訂提示詞；`{text}` 會替換成選取文字。
- Sakura 模型輸出以簡體中文為主。

## Requirements
+ Windows 10 or newer (Chromium 158 requirement; no Windows 7/8/8.1 support).
+ [.NET 11.0 Desktop Runtime](https://dotnet.microsoft.com/en-us/download/dotnet/11.0) matching the build architecture (x64 by default).
+ [Visual C++ 2022 Redistributable (x64)](https://aka.ms/vs/17/release/vc_redist.x64.exe) matching the build architecture.

## Build
The project is an SDK-style project using `PackageReference` (no `packages.config`); NuGet restore happens automatically.

```
dotnet build AeroEpubViewer.sln -c Release -p:Platform=x64
```
`compile.bat` does the same thing and falls back to MSBuild when the .NET SDK is not installed. `package-release.ps1` builds and packs the release zip (used as-is by the GitHub Actions workflow, which restores with `dotnet restore`).

The default `dotnet build` (AnyCPU) also works: native CEF binaries stay in the `runtimes\win-{x86,x64,arm64}\native\` sub-folders and are found at startup through a PATH bootstrap in `Program.Main` (`EnablePortableCefRuntimeResolution`). Prefer the platform builds for release zips — they put all CEF binaries next to the exe, which is what `package-release.ps1` ships.

The project targets `net11.0-windows`. Current dependencies: CefSharp.WinForms.NETCore 158.0.70 (Chromium 158), SharpCompress 1.0.0, and the per-architecture `chromiumembeddedframework.runtime.win-*` 158.0.7 CEF binaries. Book content keeps being served through the custom `aeroepub://` scheme (`AeroEpubSchemeHandlerFactory`), registered as a standard/secure/CORS-enabled scheme.

## 开发计划

见[to-do.md](https://github.com/Aeroblast/AeroEpubViewer/blob/master/to-do.md)
