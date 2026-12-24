using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.IO;
using CefSharp;
using CefSharp.Web;
using CefSharp.WinForms;
using AeroEpub;
namespace AeroEpubViewer
{
    public static class Program
    {

        public static EpubFile epub;
        public static string cachePath = Path.GetTempPath() + "AEVCache";
        public static string BookFilter = "电子书与漫画|*.epub;*.zip;*.cbz;*.rar;*.cbr;*.kfx;*.kfx-zip;*.kfxzip|ePUB电子书(*.epub)|*.epub|Kindle KFX(*.kfx;*.kfx-zip;*.kfxzip)|*.kfx;*.kfx-zip;*.kfxzip|图片压缩档(*.zip;*.cbz;*.rar;*.cbr)|*.zip;*.cbz;*.rar;*.cbr";
        /// <summary>
        /// 应用程序的主入口点。
        /// </summary>
        [STAThread]
        static void Main(string[] args)
        {
#if !DEBUG
            try
            {
#endif
                // 註冊字碼頁提供者：.NET 只內建 UTF-8／ASCII／Latin1，
                // 沒有註冊的話，ZIP 內非 UTF-8 旗標的日文／中文檔名（EpubFile、字典 zip）
                // 會解碼失敗或亂碼（.NET Framework 不需要這行，現代 .NET 必須）。
                System.Text.Encoding.RegisterProvider(System.Text.CodePagesEncodingProvider.Instance);

                // 讓 portable（AnyCPU）佈局找得到 libcef.dll 等原生檔案（見方法說明）。
                EnablePortableCefRuntimeResolution();

                // .NET 版 WinForms 的 DPI 感知設定（取代舊 manifest 裡的 <dpiAware>true</dpiAware>，
                // 必須在任何視窗建立前呼叫）。
                Application.SetHighDpiMode(HighDpiMode.SystemAware);
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);

                // 快取設定必須在開書前載入；清理在背景執行，不影響啟動。
                try { UserSettings.ReadSettings(); }
                catch (Exception) { }
                KfxCache.StartSweep();
                DictService.StartWarmup();

                if (args.Length > 0)
                    if (File.Exists(args[0]))
                    {
                        ReadBook(args[0]);
                    }
                    else { MessageBox.Show("文件不存在:" + args[0]); }
                else
                {
                    OpenFileDialog dialog = new OpenFileDialog();
                    dialog.Multiselect = false;
                    dialog.Title = "请选择书";
                    dialog.Filter = BookFilter;
                    if (dialog.ShowDialog() == System.Windows.Forms.DialogResult.OK)
                    {
                        ReadBook(dialog.FileName);
                    }
                }
                try
                {
                    Util.DeleteDir(cachePath);
                }
                catch (Exception) { }
#if !DEBUG
            }
            catch (Exception e)
            {
                MessageBox.Show(e.ToString());
            }
#endif
        }
        /// <summary>
        /// RID-specific（x64/x86）build 的原生檔案都在 exe 旁邊，這裡直接返回。
        /// Portable（AnyCPU、無 RuntimeIdentifier）build 的 libcef.dll 等在
        /// runtimes\&lt;rid&gt;\native\，而 CefSharp.Core.Runtime.dll 以靜態匯入引用
        /// libcef.dll——OS loader 只搜尋 dll 同目錄、系統目錄與 PATH，不看 deps.json，
        /// 所以必須在 CefSharp 初始化前把該資料夾加進 PATH，否則會
        /// FileNotFoundException（Could not load ... CefSharp.Core.Runtime.dll）。
        /// </summary>
        static void EnablePortableCefRuntimeResolution()
        {
            string runtimesDir = Path.Combine(AppContext.BaseDirectory, "runtimes");
            if (!Directory.Exists(runtimesDir)) return;

            string rid = System.Runtime.InteropServices.RuntimeInformation.ProcessArchitecture ==
                System.Runtime.InteropServices.Architecture.X86 ? "win-x86"
                : System.Runtime.InteropServices.RuntimeInformation.ProcessArchitecture ==
                System.Runtime.InteropServices.Architecture.Arm64 ? "win-arm64"
                : "win-x64";
            string nativeDir = Path.Combine(runtimesDir, rid, "native");
            if (Directory.Exists(nativeDir))
            {
                // 也會被 CefSharp.BrowserSubprocess.exe（子行程）繼承。
                Environment.SetEnvironmentVariable("PATH",
                    nativeDir + Path.PathSeparator + (Environment.GetEnvironmentVariable("PATH") ?? ""));
            }
        }

        public static EpubFile OpenEpubFile(string bookPath)
        {
            return ImageArchive.IsArchive(bookPath) ? ImageArchive.Open(bookPath) : new EpubFile(bookPath);
        }

        /// <summary>必要時先把 KFX 轉成快取中的 EPUB，回傳實際要開啟的檔案路徑。</summary>
        public static string PrepareBook(string bookPath, Action<int?> progress, CancellationToken ct)
        {
            return KfxConverter.IsKfx(bookPath) ? KfxConverter.Convert(bookPath, progress, ct) : bookPath;
        }

        static void ReadBook(string bookPath)
        {
            string openPath = bookPath;
            if (KfxConverter.IsKfx(bookPath))
            {
                try
                {
                    using (var progress = new KfxProgressForm(null))
                    {
                        openPath = progress.Run(delegate (Action<int?> report, CancellationToken ct)
                        {
                            return KfxConverter.Convert(bookPath, report, ct);
                        });
                    }
                }
                catch (OperationCanceledException)
                {
                    return;
                }
                catch (EpubErrorException e)
                {
                    ShowEpubError(bookPath, e.Message);
                    return;
                }
                catch (Exception e)
                {
                    ShowEpubError(bookPath, e.ToString());
                    return;
                }
            }

            try
            {
                epub = OpenEpubFile(openPath);
            }
            catch (EpubErrorException e)
            {
                ShowEpubError(bookPath, e.Message);
                return;
            }
            catch (System.IO.IOException e)
            {
                ShowEpubError(bookPath, e.Message);
                return;
            }
            catch (Exception e)
            {
                ShowEpubError(bookPath, e.ToString());
                return;
            }
            if (openPath != bookPath)
            {
                // 資訊頁與下次開檔的預設目錄要指向原始 KFX，而不是快取目錄。
                epub.path = bookPath;
                epub.filename = Path.GetFileNameWithoutExtension(bookPath);
            }
            try
            {
                TocManage.Parse();
            }
            catch (EpubErrorException e)
            {
                ShowEpubError(bookPath, e.Message);
                if (e.Fatal) return;
            }
            catch (Exception e)
            {
                ShowEpubError(bookPath, e.ToString());
                return;
            }
            var settings = new CefSettings();
            if (epub.language != "")
                settings.Locale = Util.TrimLanguageCode(epub.language);

            // CefSharp 158 no longer exposes BrowserSettings.WebSecurity, so the custom
            // scheme is registered as a standard + secure + CORS-enabled scheme instead.
            // This keeps viewer/book/app requests same-origin (aeroepub://domain/...),
            // which is what the old "disable web security" workaround used to guarantee.
            settings.RegisterScheme(new CefCustomScheme
            {
                SchemeName = AeroEpubSchemeHandlerFactory.SchemeName,
                IsStandard = true,
                IsSecure = true,
                IsCorsEnabled = true,
                IsFetchEnabled = true,
                SchemeHandlerFactory = new AeroEpubSchemeHandlerFactory()
            });
            settings.CachePath = cachePath;
            Cef.Initialize(settings);
            ReadingState.Load(epub.path, epub.spine.Count(i => i.linear), out ResizeManage.index, out ResizeManage.percent);
            Application.Run(new EpubViewer());
        }
        public static void ShowEpubError(string bookPath, string detail)
        {
            MessageBox.Show("讀取檔案時發生錯誤:\n" + bookPath + "\n\n" + detail);
        }
    }



}
