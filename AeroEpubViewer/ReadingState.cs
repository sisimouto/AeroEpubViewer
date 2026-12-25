using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace AeroEpubViewer
{
    /// <summary>
    /// 跨次啟動保存的狀態：各書閱讀位置 (UserSettings\progress.txt) 與視窗位置 (UserSettings\window.txt)。
    /// </summary>
    static class ReadingState
    {
        const int MaxBooks = 500;
        static readonly object gate = new object();
        static string ProgressFile { get { return Path.Combine(UserSettings.settingsPath, "progress.txt"); } }
        static string WindowFile { get { return Path.Combine(UserSettings.settingsPath, "window.txt"); } }

        // 每行: spine index <TAB> 章內比例 <TAB> 書的完整路徑；最近閱讀的排在前面。
        static List<string[]> ReadProgress()
        {
            if (!File.Exists(ProgressFile)) return new List<string[]>();
            return File.ReadAllLines(ProgressFile)
                .Select(l => l.Split(new char[] { '\t' }, 3))
                .Where(p => p.Length == 3)
                .ToList();
        }

        static bool SameBook(string a, string b)
        {
            return string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>取得書的上次位置；沒有紀錄時為開頭。</summary>
        public static void Load(string bookPath, int spineCount, out string index, out float percent)
        {
            index = "0";
            percent = 0;
            try
            {
                string full = Path.GetFullPath(bookPath);
                lock (gate)
                {
                    var p = ReadProgress().FirstOrDefault(x => SameBook(x[2], full));
                    int i;
                    float f;
                    if (p == null
                        || !int.TryParse(p[0], out i) || i < 0 || i >= spineCount
                        || !float.TryParse(p[1], NumberStyles.Float, CultureInfo.InvariantCulture, out f)) return;
                    index = i.ToString();
                    percent = f;
                }
            }
            catch (Exception) { }
        }

        public static void Save(string bookPath, int index, float percent)
        {
            try
            {
                string full = Path.GetFullPath(bookPath);
                lock (gate)
                {
                    var list = ReadProgress();
                    list.RemoveAll(x => SameBook(x[2], full));
                    list.Insert(0, new string[] { index.ToString(), percent.ToString("R", CultureInfo.InvariantCulture), full });
                    WriteAtomic(ProgressFile, list.Take(MaxBooks).Select(x => string.Join("\t", x)));
                }
            }
            catch (Exception e) { Log.log("[Warn]Save progress: " + e.Message); }
        }

        static void WriteAtomic(string path, IEnumerable<string> lines)
        {
            Directory.CreateDirectory(UserSettings.settingsPath);
            string temp = path + ".tmp";
            File.WriteAllLines(temp, lines);
            if (File.Exists(path)) File.Replace(temp, path, null);
            else File.Move(temp, path);
        }

        public static void RestoreWindow(Form form)
        {
            form.StartPosition = FormStartPosition.CenterScreen;
            try
            {
                if (!File.Exists(WindowFile)) return;
                string[] p = File.ReadAllText(WindowFile).Trim().Split(',');
                if (p.Length != 5) return;
                var bounds = new Rectangle(int.Parse(p[0]), int.Parse(p[1]), int.Parse(p[2]), int.Parse(p[3]));
                // 螢幕配置改變後，標題列若已看不到就改回置中。
                var titleBar = new Rectangle(bounds.X, bounds.Y, bounds.Width, 30);
                bool visible = Screen.AllScreens.Any(s =>
                {
                    var part = Rectangle.Intersect(s.WorkingArea, titleBar);
                    return part.Width >= 100 && part.Height >= 10;
                });
                if (!visible || bounds.Width < 200 || bounds.Height < 200) return;
                form.StartPosition = FormStartPosition.Manual;
                form.Bounds = bounds;
                if (p[4] == "1") form.WindowState = FormWindowState.Maximized;
            }
            catch (Exception) { }
        }

        public static void SaveWindow(Form form)
        {
            try
            {
                Rectangle b = form.WindowState == FormWindowState.Normal ? form.Bounds : form.RestoreBounds;
                int max = form.WindowState == FormWindowState.Maximized ? 1 : 0;
                WriteAtomic(WindowFile, new string[] { $"{b.X},{b.Y},{b.Width},{b.Height},{max}" });
            }
            catch (Exception e) { Log.log("[Warn]Save window: " + e.Message); }
        }
    }
}
