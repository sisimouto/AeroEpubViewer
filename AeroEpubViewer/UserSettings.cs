using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace AeroEpubViewer
{
    class UserSettings
    {
        public static string settingsPath = System.AppDomain.CurrentDomain.BaseDirectory + "UserSettings\\";

        //path
        static string generalSetting = Path.Combine(settingsPath, "general.txt");
        static string fontSetting = Path.Combine(settingsPath, "font.txt");

        //general
        public static string theme = "default";
        public static string warmColor = "#ffe6a0";
        public static string uiLanguage = "ja";
        public static bool paged = true;

        //kfx cache
        public static bool kfxCacheEnabled = true;
        public static int kfxCacheMaxMB = 1024;
        public static int kfxCacheDays = 7;

        //kfx converter
        public static string kfx2EpubPath = "";

        //dictionary
        public static string dictPath = "";
        public static bool dictSelection = true;

        //translation (local llama.cpp OpenAI-compatible API)
        public static string translateApiUrl = "http://127.0.0.1:8080";
        public static string translateModel = "";
        public static bool translateSelection = false;
        public static string translateSystem = "";
        public static string translateUserTemplate = "";

        //font
        public static int bookFontSize = 26;
        public static Dictionary<string, string[]> fontFamilySettings = new Dictionary<string, string[]>();

        //user files
        public static string userBookCss = Path.Combine(settingsPath, "user-book.css");
        public static string userBookCssContent = null;
        public static string userBookCss_ltr = Path.Combine(settingsPath, "user-book-ltr.css");
        public static string userBookCssContent_ltr = null;
        public static string userBookCss_rtl = Path.Combine(settingsPath, "user-book-rtl.css");
        public static string userBookCssContent_rtl = null;

        public static string GetJson()
        {
            return "{" +
                $"\"bookFontSize\":{bookFontSize}," +
                $"\"viewerTheme\":\"{theme}\"," +
                $"\"warmColor\":\"{warmColor}\"," +
                $"\"uiLanguage\":\"{uiLanguage}\"," +
                $"\"paged\":{paged.ToString().ToLowerInvariant()}," +
                $"\"dictSelection\":{dictSelection.ToString().ToLowerInvariant()}," +
                $"\"translateSelection\":{translateSelection.ToString().ToLowerInvariant()}"
                + "}";
        }
        public static void ReadSettings()
        {
            bool hasFontSetting = File.Exists(fontSetting);
            bool hasGeneralSetting = File.Exists(generalSetting);
            bool hasKfxCacheEnabled = false;
            bool hasKfxCacheMaxMB = false;
            bool hasKfxCacheDays = false;
            bool hasKfx2EpubPath = false;
            bool hasDictPath = false;
            bool hasDictSelection = false;
            bool hasTranslateApiUrl = false;
            bool hasTranslateModel = false;
            bool hasTranslateSelection = false;
            bool hasTranslateSystem = false;
            bool hasTranslateTemplate = false;

            if (hasFontSetting)
            {
                string line;
                using (var file = new StreamReader(fontSetting))
                    while ((line = file.ReadLine()) != null)
                    {
                        string[] para = GetPara(line);
                        if (para.Length == 2 && para[0] == "BookFontSize") { if (!int.TryParse(para[1], out bookFontSize)) bookFontSize = 26; }
                        if (para.Length >= 3)
                        {
                            string code = Util.TrimLanguageCode(para[0]);
                            if (Util.isLanguageCode(code))
                            {
                                if (!fontFamilySettings.ContainsKey(code))
                                    fontFamilySettings.Add(code, para);
                            }
                        }
                    }
            }
            if (File.Exists(generalSetting))
            {
                string line;
                using (var file = new StreamReader(generalSetting))
                    while ((line = file.ReadLine()) != null)
                    {
                        string[] para = GetPara(line);
                        if (para.Length == 2)
                            switch (para[0])
                            {
                                case "Theme":
                                    theme = para[1].ToLower();
                                    break;
                                case "WarmColor":
                                    warmColor = para[1];
                                    ImageHack.SetWarmColor(warmColor);
                                    break;
                                case "UiLanguage":
                                    uiLanguage = para[1];
                                    if (uiLanguage != "ja" && uiLanguage != "zh-TW" && uiLanguage != "zh-CN" && uiLanguage != "en")
                                        uiLanguage = "ja";
                                    break;
                                case "Paged":
                                    if (!bool.TryParse(para[1], out paged)) paged = true;
                                    break;
                                case "KfxCacheEnabled":
                                    if (!bool.TryParse(para[1], out kfxCacheEnabled)) kfxCacheEnabled = true;
                                    hasKfxCacheEnabled = true;
                                    break;
                                case "KfxCacheMaxMB":
                                    if (!int.TryParse(para[1], out kfxCacheMaxMB) || kfxCacheMaxMB <= 0) kfxCacheMaxMB = 1024;
                                    hasKfxCacheMaxMB = true;
                                    break;
                                case "KfxCacheDays":
                                    if (!int.TryParse(para[1], out kfxCacheDays) || kfxCacheDays <= 0) kfxCacheDays = 7;
                                    hasKfxCacheDays = true;
                                    break;
                                case "Kfx2EpubPath":
                                    kfx2EpubPath = para[1];
                                    hasKfx2EpubPath = true;
                                    break;
                                case "DictPath":
                                    dictPath = para[1];
                                    hasDictPath = true;
                                    break;
                                case "DictSelection":
                                    if (!bool.TryParse(para[1], out dictSelection)) dictSelection = true;
                                    hasDictSelection = true;
                                    break;
                                case "TranslateApiUrl":
                                    translateApiUrl = para[1];
                                    hasTranslateApiUrl = true;
                                    break;
                                case "TranslateModel":
                                    translateModel = para[1];
                                    hasTranslateModel = true;
                                    break;
                                case "TranslateSelection":
                                    if (!bool.TryParse(para[1], out translateSelection)) translateSelection = false;
                                    hasTranslateSelection = true;
                                    break;
                                case "TranslateSystem":
                                    translateSystem = para[1];
                                    hasTranslateSystem = true;
                                    break;
                                case "TranslateUserTemplate":
                                    translateUserTemplate = para[1];
                                    hasTranslateTemplate = true;
                                    break;
                            }
                    }
            }
            if (File.Exists(userBookCss))
            {
                userBookCssContent = File.ReadAllText(userBookCss);
            }
            if (File.Exists(userBookCss_ltr))
            {
                userBookCssContent_ltr = File.ReadAllText(userBookCss_ltr);
            }
            if (File.Exists(userBookCss_rtl))
            {
                userBookCssContent_rtl = File.ReadAllText(userBookCss_rtl);
            }
            HtmlHack.LoadUser();

            if (!hasFontSetting || !hasGeneralSetting)
                WriteSettings();
            else if (!hasKfxCacheEnabled || !hasKfxCacheMaxMB || !hasKfxCacheDays || !hasKfx2EpubPath)
                AppendMissingKfxSettings(hasKfxCacheEnabled, hasKfxCacheMaxMB, hasKfxCacheDays, hasKfx2EpubPath);
            if (!hasDictPath || !hasDictSelection)
                AppendMissingDictSettings(hasDictPath, hasDictSelection);
            if (!hasTranslateApiUrl || !hasTranslateModel || !hasTranslateSelection)
                AppendMissingTranslateSettings(hasTranslateApiUrl, hasTranslateModel, hasTranslateSelection);
            if (!hasTranslateSystem || !hasTranslateTemplate)
                AppendMissingTranslatePromptSettings(hasTranslateSystem, hasTranslateTemplate);
        }
        static void AppendMissingKfxSettings(bool hasEnabled, bool hasMaxMB, bool hasDays, bool hasPath)
        {
            try
            {
                using (var writer = new StreamWriter(generalSetting, true))
                {
                    if (!hasEnabled) writer.WriteLine($"KfxCacheEnabled, {kfxCacheEnabled}");
                    if (!hasMaxMB) writer.WriteLine($"KfxCacheMaxMB, {kfxCacheMaxMB}");
                    if (!hasDays) writer.WriteLine($"KfxCacheDays, {kfxCacheDays}");
                    if (!hasPath) writer.WriteLine($"Kfx2EpubPath, {kfx2EpubPath}");
                }
            }
            catch (Exception) { }
        }
        static void AppendMissingDictSettings(bool hasPath, bool hasSelection)
        {
            try
            {
                using (var writer = new StreamWriter(generalSetting, true))
                {
                    if (!hasPath) writer.WriteLine($"DictPath, {dictPath}");
                    if (!hasSelection) writer.WriteLine($"DictSelection, {dictSelection}");
                }
            }
            catch (Exception) { }
        }
        static void AppendMissingTranslateSettings(bool hasApiUrl, bool hasModel, bool hasSelection)
        {
            try
            {
                using (var writer = new StreamWriter(generalSetting, true))
                {
                    if (!hasApiUrl) writer.WriteLine($"TranslateApiUrl, {translateApiUrl}");
                    if (!hasModel) writer.WriteLine($"TranslateModel, {translateModel}");
                    if (!hasSelection) writer.WriteLine($"TranslateSelection, {translateSelection}");
                }
            }
            catch (Exception) { }
        }
        static void AppendMissingTranslatePromptSettings(bool hasSystem, bool hasTemplate)
        {
            try
            {
                using (var writer = new StreamWriter(generalSetting, true))
                {
                    if (!hasSystem) writer.WriteLine($"TranslateSystem, {translateSystem}");
                    if (!hasTemplate) writer.WriteLine($"TranslateUserTemplate, {translateUserTemplate}");
                }
            }
            catch (Exception) { }
        }
        public static void WriteSettings()
        {
            if (!Directory.Exists(settingsPath)) Directory.CreateDirectory(settingsPath);

            // Write general settings
            using (var writer = new StreamWriter(generalSetting, false))
            {
                writer.WriteLine($"Theme, {theme}");
                writer.WriteLine($"WarmColor, {warmColor}");
                writer.WriteLine($"UiLanguage, {uiLanguage}");
                writer.WriteLine($"Paged, {paged}");
                writer.WriteLine($"KfxCacheEnabled, {kfxCacheEnabled}");
                writer.WriteLine($"KfxCacheMaxMB, {kfxCacheMaxMB}");
                writer.WriteLine($"KfxCacheDays, {kfxCacheDays}");
                writer.WriteLine($"Kfx2EpubPath, {kfx2EpubPath}");
                writer.WriteLine($"DictPath, {dictPath}");
                writer.WriteLine($"DictSelection, {dictSelection}");
                writer.WriteLine($"TranslateApiUrl, {translateApiUrl}");
                writer.WriteLine($"TranslateModel, {translateModel}");
                writer.WriteLine($"TranslateSelection, {translateSelection}");
                writer.WriteLine($"TranslateSystem, {translateSystem}");
                writer.WriteLine($"TranslateUserTemplate, {translateUserTemplate}");
            }

            // Write font settings
            using (var writer = new StreamWriter(fontSetting, false))
            {
                writer.WriteLine($"BookFontSize, {bookFontSize}");
            }
        }
        static string[] GetPara(string line)
        {
            string[] r = line.Split(',');
            for (int i = 0; i < r.Length; i++)
                r[i] = Util.Trim(r[i]);
            return r;
        }
    }
}
