using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Threading.Tasks;

namespace AeroEpubViewer
{
    /// <summary>
    /// 以 Yomitan／Yomichan 格式的 zip 字典提供選字查詢。
    /// 只讀取 term_bank_*.json，並把渲染後的釋義快取到 Cache\dict，
    /// 之後啟動直接讀索引，不必重新解析整份字典。
    /// </summary>
    internal static class DictService
    {
        const int CacheVersion = 1;
        const int CacheMagic = 0x41455644; // "AEVD"
        const int MaxHtmlPerEntry = 20000;
        const int MaxEntriesPerQuery = 30;
        const int MaxPrefixScan = 500;
        const int MaxSubstringLength = 12;
        const int MaxSubstringHits = 10;

        sealed class Entry
        {
            public string Term;
            public string Reading;
            public string Dict;
            public string DataPath;
            public long Offset;
            public int Length;
        }

        static readonly JsonSerializerOptions jsonOutput = new JsonSerializerOptions
        {
            // 結果只給 JSON.parse 使用，中日文不必跳脫成 \uXXXX。
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
        };
        static readonly JsonDocumentOptions jsonInput = new JsonDocumentOptions
        {
            AllowTrailingCommas = true,
            CommentHandling = JsonCommentHandling.Skip,
            MaxDepth = 256
        };
        static readonly object sync = new object();
        static readonly List<Entry> entries = new List<Entry>();
        static readonly List<string> styles = new List<string>();
        static int[] termOrder = new int[0];
        static int[] readingOrder = new int[0];

        static Task loadTask;
        static volatile bool loaded;
        static string status = "idle";
        static string statusDetail = "";
        static string statusPath = "";
        static int loadedDicts;
        static int totalDicts;

        static readonly HashSet<string> AllowedTags = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "div", "span", "br", "p", "b", "strong", "i", "em", "u", "s", "small", "sup", "sub",
            "ruby", "rt", "rp", "ul", "ol", "li", "table", "thead", "tbody", "tr", "td", "th",
            "h1", "h2", "h3", "h4", "h5", "h6", "details", "summary", "hr", "blockquote",
            "section", "figure", "figcaption"
        };

        /// <summary>字典目錄：DictPath 為空時使用 exe 目錄下的 dict\。</summary>
        public static string GetDirectory()
        {
            string configured = UserSettings.dictPath;
            if (string.IsNullOrEmpty(configured))
                return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "dict");

            configured = Environment.ExpandEnvironmentVariables(configured.Trim());
            if (!Path.IsPathRooted(configured))
                configured = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, configured);
            return configured;
        }

        /// <summary>索引與釋義快取目錄。安裝目錄不可寫時退回使用者暫存區。</summary>
        static string GetCacheDir()
        {
            string preferred = Path.Combine(KfxCache.Root, "dict");
            try
            {
                Directory.CreateDirectory(preferred);
                return preferred;
            }
            catch (Exception)
            {
                string fallback = Path.Combine(Path.GetTempPath(), "AEVDictCache");
                try { Directory.CreateDirectory(fallback); }
                catch (Exception) { }
                return fallback;
            }
        }

        /// <summary>在背景建立或載入索引；重複呼叫只會執行一次。</summary>
        public static void StartWarmup()
        {
            lock (sync)
            {
                if (loadTask == null)
                    loadTask = Task.Run(delegate { LoadAll(); });
            }
        }

        static void SetStatus(string value, string detail)
        {
            status = value;
            statusDetail = detail ?? "";
        }

        static void LoadAll()
        {
            try
            {
                string dir = GetDirectory();
                statusPath = dir;

                List<string> zips = new List<string>();
                if (File.Exists(dir))
                {
                    if (dir.EndsWith(".zip", StringComparison.OrdinalIgnoreCase)) zips.Add(dir);
                }
                else if (Directory.Exists(dir))
                {
                    zips.AddRange(Directory.GetFiles(dir, "*.zip", SearchOption.AllDirectories));
                }
                else
                {
                    SetStatus("nodir", "找不到字典目錄：" + dir);
                    return;
                }

                zips = zips
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .OrderBy(x => x, StringComparer.OrdinalIgnoreCase)
                    .ToList();

                if (zips.Count == 0)
                {
                    SetStatus("empty", "字典目錄中沒有 .zip 檔：" + dir);
                    return;
                }

                totalDicts = zips.Count;
                loadedDicts = 0;
                status = "loading";

                List<Entry> all = new List<Entry>();
                List<string> allStyles = new List<string>();

                foreach (string zipPath in zips)
                {
                    try
                    {
                        string hash = GetZipHash(zipPath);
                        string cacheDir = GetCacheDir();
                        string idxPath = Path.Combine(cacheDir, hash + ".idx");
                        string datPath = Path.Combine(cacheDir, hash + ".dat");
                        string cssPath = Path.Combine(cacheDir, hash + ".css");

                        List<Entry> list;
                        string css;
                        if (File.Exists(idxPath) && File.Exists(datPath))
                        {
                            list = ReadIndex(idxPath, datPath);
                            css = ReadTextFile(cssPath);
                        }
                        else
                        {
                            list = BuildIndex(zipPath, hash, idxPath, datPath);
                            css = ReadCssFromZip(zipPath);
                            WriteTextFile(cssPath, css);
                        }

                        all.AddRange(list);
                        if (!string.IsNullOrEmpty(css)) allStyles.Add(css);
                        loadedDicts++;
                    }
                    catch (Exception e)
                    {
                        Log.log("[Dict] " + zipPath + " 載入失敗：" + e.Message);
                    }
                }

                if (all.Count == 0)
                {
                    SetStatus("error", "字典載入失敗，或 zip 內沒有 term_bank_*.json。");
                    return;
                }

                int[] tOrder = Enumerable.Range(0, all.Count)
                    .OrderBy(i => all[i].Term, StringComparer.Ordinal)
                    .ToArray();
                int[] rOrder = Enumerable.Range(0, all.Count)
                    .Where(i => !string.IsNullOrEmpty(all[i].Reading))
                    .OrderBy(i => all[i].Reading, StringComparer.Ordinal)
                    .ToArray();

                lock (sync)
                {
                    entries.Clear();
                    entries.AddRange(all);
                    styles.Clear();
                    styles.AddRange(allStyles);
                    termOrder = tOrder;
                    readingOrder = rOrder;
                    loaded = true;
                    status = "ok";
                    statusDetail = "";
                }

                Log.log("[Dict] 已載入 " + all.Count + " 個詞條（" + loadedDicts + " 本字典）。");
            }
            catch (Exception e)
            {
                SetStatus("error", e.ToString());
                Log.log("[Dict] 載入失敗：" + e.ToString());
            }
        }

        static string GetZipHash(string zipPath)
        {
            FileInfo fi = new FileInfo(zipPath);
            string raw = fi.FullName.ToLowerInvariant() + "|" + fi.Length + "|" +
                         fi.LastWriteTimeUtc.Ticks + "|" + CacheVersion;
            using (SHA1 sha = SHA1.Create())
            {
                byte[] hash = sha.ComputeHash(Encoding.UTF8.GetBytes(raw));
                StringBuilder sb = new StringBuilder(hash.Length * 2);
                foreach (byte b in hash) sb.Append(b.ToString("x2"));
                return sb.ToString(0, 16);
            }
        }

        static string ReadTextFile(string path)
        {
            try { return File.Exists(path) ? File.ReadAllText(path, Encoding.UTF8) : ""; }
            catch (Exception) { return ""; }
        }

        static void WriteTextFile(string path, string text)
        {
            if (string.IsNullOrEmpty(text)) return;
            try { File.WriteAllText(path, text, new UTF8Encoding(false)); }
            catch (Exception) { }
        }

        static void TryDelete(string path)
        {
            try { if (File.Exists(path)) File.Delete(path); }
            catch (Exception) { }
        }

        static string ReadZipEntry(ZipArchiveEntry entry)
        {
            using (Stream s = entry.Open())
            using (StreamReader r = new StreamReader(s, Encoding.UTF8, true))
                return r.ReadToEnd();
        }

        static string ReadCssFromZip(string zipPath)
        {
            try
            {
                using (ZipArchive zip = ZipFile.OpenRead(zipPath))
                {
                    ZipArchiveEntry css = zip.GetEntry("styles.css");
                    if (css == null) return "";
                    return ReadZipEntry(css);
                }
            }
            catch (Exception) { return ""; }
        }

        /// <summary>解析 zip 內的 term_bank，寫出 .dat（釋義 HTML）與 .idx（索引）。</summary>
        static List<Entry> BuildIndex(string zipPath, string hash, string idxPath, string datPath)
        {
            string cacheDir = Path.GetDirectoryName(idxPath);
            string datTmp = Path.Combine(cacheDir, hash + ".dat.tmp");
            string idxTmp = Path.Combine(cacheDir, hash + ".idx.tmp");
            List<Entry> result = new List<Entry>();
            string title = Path.GetFileNameWithoutExtension(zipPath);

            try
            {
                long offset = 0;
                using (FileStream dat = new FileStream(datTmp, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    using (ZipArchive zip = ZipFile.OpenRead(zipPath))
                    {
                        ZipArchiveEntry indexEntry = zip.GetEntry("index.json");
                        if (indexEntry != null)
                        {
                            try
                            {
                                using (JsonDocument index = JsonDocument.Parse(ReadZipEntry(indexEntry), jsonInput))
                                {
                                    string t = GetString(index.RootElement, "title");
                                    if (!string.IsNullOrEmpty(t)) title = t;
                                }
                            }
                            catch (Exception) { }
                        }

                        List<ZipArchiveEntry> banks = zip.Entries
                            .Where(e => e.FullName.StartsWith("term_bank_", StringComparison.OrdinalIgnoreCase) &&
                                        e.FullName.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
                            .OrderBy(e => e.FullName, StringComparer.Ordinal)
                            .ToList();

                        foreach (ZipArchiveEntry bank in banks)
                        {
                            string json = ReadZipEntry(bank);
                            if (string.IsNullOrEmpty(json)) continue;

                            JsonDocument parsed;
                            try { parsed = JsonDocument.Parse(json, jsonInput); }
                            catch (Exception e)
                            {
                                Log.log("[Dict] " + bank.FullName + " 解析失敗：" + e.Message);
                                continue;
                            }

                            using (parsed)
                            {
                                if (parsed.RootElement.ValueKind != JsonValueKind.Array) continue;

                                foreach (JsonElement row in parsed.RootElement.EnumerateArray())
                                {
                                    if (row.ValueKind != JsonValueKind.Array || row.GetArrayLength() < 6) continue;

                                    string term, reading, html;
                                    try
                                    {
                                        term = AsString(row[0]);
                                        if (string.IsNullOrEmpty(term)) continue;
                                        reading = AsString(row[1]) ?? "";
                                        html = RenderGlossary(row[5]);
                                    }
                                    catch (InvalidOperationException e)
                                    {
                                        // 例如不成對的 surrogate：只略過這一筆。
                                        Log.log("[Dict] " + bank.FullName + " 略過詞條：" + e.Message);
                                        continue;
                                    }
                                    if (html.Length > MaxHtmlPerEntry)
                                        html = html.Substring(0, MaxHtmlPerEntry);

                                    byte[] bytes = Encoding.UTF8.GetBytes(html);
                                    result.Add(new Entry
                                    {
                                        Term = term,
                                        Reading = reading,
                                        Dict = title,
                                        DataPath = datPath,
                                        Offset = offset,
                                        Length = bytes.Length
                                    });
                                    dat.Write(bytes, 0, bytes.Length);
                                    offset += bytes.Length;
                                }
                            }
                        }
                    }
                }

                using (BinaryWriter bw = new BinaryWriter(
                    new FileStream(idxTmp, FileMode.Create, FileAccess.Write, FileShare.None), Encoding.UTF8))
                {
                    bw.Write(CacheMagic);
                    bw.Write(CacheVersion);
                    bw.Write(title);
                    bw.Write(result.Count);
                    foreach (Entry e in result)
                    {
                        bw.Write(e.Term ?? "");
                        bw.Write(e.Reading ?? "");
                        bw.Write(e.Dict ?? "");
                        bw.Write(e.Offset);
                        bw.Write(e.Length);
                    }
                }

                TryDelete(idxPath);
                TryDelete(datPath);
                File.Move(datTmp, datPath);
                File.Move(idxTmp, idxPath);
                return result;
            }
            catch (Exception)
            {
                TryDelete(datTmp);
                TryDelete(idxTmp);
                throw;
            }
        }

        static List<Entry> ReadIndex(string idxPath, string datPath)
        {
            List<Entry> list = new List<Entry>();
            using (BinaryReader br = new BinaryReader(
                new FileStream(idxPath, FileMode.Open, FileAccess.Read, FileShare.Read), Encoding.UTF8))
            {
                if (br.ReadInt32() != CacheMagic)
                    throw new InvalidDataException("字典索引格式不符。");
                if (br.ReadInt32() != CacheVersion)
                    throw new InvalidDataException("字典索引版本不符。");

                br.ReadString(); // title，實際名稱存在每一筆上
                int count = br.ReadInt32();
                for (int i = 0; i < count; i++)
                {
                    Entry e = new Entry();
                    e.Term = br.ReadString();
                    e.Reading = br.ReadString();
                    e.Dict = br.ReadString();
                    e.Offset = br.ReadInt64();
                    e.Length = br.ReadInt32();
                    e.DataPath = datPath;
                    list.Add(e);
                }
            }
            return list;
        }

        /// <summary>查詢單字或句子；回傳給前端解析的 JSON。</summary>
        public static string Query(string text)
        {
            try
            {
                return QueryCore(text);
            }
            catch (Exception e)
            {
                // 查詢失敗只回傳錯誤，不可讓例外跨到 CEF 原生邊界。
                Log.log("[Dict] 查詢失敗：" + e);
                return ErrorJson(text, e.Message);
            }
        }

        static string QueryCore(string text)
        {
            StartWarmup();
            if (!loaded) return StatusJson();

            text = Normalize(text);
            if (text.Length == 0)
                return ResultJson("noresult", text, new List<Dictionary<string, object>>());

            List<Entry> hits = new List<Entry>();
            HashSet<Entry> seen = new HashSet<Entry>();

            lock (sync)
            {
                AddExact(termOrder, false, text, hits, seen);
                AddPrefix(termOrder, false, text, hits, seen);
                if (hits.Count < MaxEntriesPerQuery)
                    AddExact(readingOrder, true, text, hits, seen);
                if (hits.Count < MaxEntriesPerQuery)
                    AddPrefix(readingOrder, true, text, hits, seen);
                if (hits.Count == 0 && text.Length > 1)
                    FindSubstrings(text, hits, seen);
            }

            List<Dictionary<string, object>> list = new List<Dictionary<string, object>>();
            foreach (Entry e in hits)
            {
                Dictionary<string, object> d = new Dictionary<string, object>();
                d["term"] = e.Term;
                d["reading"] = e.Reading;
                d["dict"] = e.Dict;
                d["html"] = LoadHtml(e);
                list.Add(d);
                if (list.Count >= MaxEntriesPerQuery) break;
            }

            return ResultJson(list.Count > 0 ? "ok" : "noresult", text, list);
        }

        /// <summary>給前端判斷字典是否就緒。</summary>
        public static string GetStatusJson()
        {
            return StatusJson();
        }

        /// <summary>合併所有字典的 styles.css。</summary>
        public static string GetStyles()
        {
            lock (sync)
            {
                if (styles.Count == 0) return "";
                return string.Join("\n", styles.ToArray());
            }
        }

        static string Normalize(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            StringBuilder sb = new StringBuilder(text.Length);
            bool space = false;
            foreach (char c in text)
            {
                bool isSpace = char.IsWhiteSpace(c) || c == '\u3000';
                if (isSpace)
                {
                    space = sb.Length > 0;
                    continue;
                }
                if (space)
                {
                    sb.Append(' ');
                    space = false;
                }
                sb.Append(c);
                if (sb.Length >= 200) break;
            }
            return sb.ToString().Trim();
        }

        static string KeyOf(Entry e, bool byReading)
        {
            return byReading ? (e.Reading ?? "") : (e.Term ?? "");
        }

        static void AddExact(int[] order, bool byReading, string key, List<Entry> hits, HashSet<Entry> seen)
        {
            int lo = 0, hi = order.Length;
            while (lo < hi)
            {
                int mid = (lo + hi) / 2;
                int cmp = string.CompareOrdinal(KeyOf(entries[order[mid]], byReading), key);
                if (cmp < 0) lo = mid + 1;
                else hi = mid;
            }
            for (int i = lo; i < order.Length && hits.Count < MaxEntriesPerQuery; i++)
            {
                Entry e = entries[order[i]];
                if (string.CompareOrdinal(KeyOf(e, byReading), key) != 0) break;
                if (seen.Add(e)) hits.Add(e);
            }
        }

        static void AddPrefix(int[] order, bool byReading, string key, List<Entry> hits, HashSet<Entry> seen)
        {
            int lo = 0, hi = order.Length;
            while (lo < hi)
            {
                int mid = (lo + hi) / 2;
                int cmp = string.CompareOrdinal(KeyOf(entries[order[mid]], byReading), key);
                if (cmp < 0) lo = mid + 1;
                else hi = mid;
            }
            if (lo < order.Length && string.CompareOrdinal(KeyOf(entries[order[lo]], byReading), key) == 0)
                lo++;

            int scanned = 0;
            for (int i = lo; i < order.Length && hits.Count < MaxEntriesPerQuery && scanned < MaxPrefixScan; i++, scanned++)
            {
                Entry e = entries[order[i]];
                string value = KeyOf(e, byReading);
                if (value.Length < key.Length ||
                    string.CompareOrdinal(value.Substring(0, key.Length), key) != 0)
                    break;
                if (seen.Add(e)) hits.Add(e);
            }
        }

        static void FindSubstrings(string text, List<Entry> hits, HashSet<Entry> seen)
        {
            for (int start = 0; start < text.Length && hits.Count < MaxSubstringHits; start++)
            {
                int maxLen = Math.Min(MaxSubstringLength, text.Length - start);
                for (int len = maxLen; len >= 1; len--)
                {
                    string sub = text.Substring(start, len);
                    List<Entry> temp = new List<Entry>();
                    HashSet<Entry> tempSeen = new HashSet<Entry>();
                    AddExact(termOrder, false, sub, temp, tempSeen);
                    if (temp.Count == 0) continue;

                    foreach (Entry e in temp)
                    {
                        if (seen.Add(e)) hits.Add(e);
                        if (hits.Count >= MaxSubstringHits) break;
                    }
                    start += len - 1;
                    break;
                }
            }
        }

        static string LoadHtml(Entry e)
        {
            if (e.Length <= 0 || string.IsNullOrEmpty(e.DataPath)) return "";
            try
            {
                using (FileStream fs = new FileStream(e.DataPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                {
                    fs.Seek(e.Offset, SeekOrigin.Begin);
                    byte[] buffer = new byte[e.Length];
                    int read = 0;
                    while (read < e.Length)
                    {
                        int n = fs.Read(buffer, read, e.Length - read);
                        if (n <= 0) break;
                        read += n;
                    }
                    return Encoding.UTF8.GetString(buffer, 0, read);
                }
            }
            catch (Exception)
            {
                return "";
            }
        }

        static string StatusJson()
        {
            Dictionary<string, object> d = new Dictionary<string, object>();
            d["status"] = status;
            d["detail"] = statusDetail;
            d["path"] = statusPath;
            d["loadedDicts"] = loadedDicts;
            d["totalDicts"] = totalDicts;
            return Serialize(d);
        }

        static string ResultJson(string statusValue, string text, List<Dictionary<string, object>> list)
        {
            Dictionary<string, object> d = new Dictionary<string, object>();
            d["status"] = statusValue;
            d["text"] = text;
            d["entries"] = list;
            return Serialize(d);
        }

        static string ErrorJson(string text, string detail)
        {
            Dictionary<string, object> d = new Dictionary<string, object>();
            d["status"] = "error";
            d["text"] = text ?? "";
            d["detail"] = detail ?? "";
            d["entries"] = new List<Dictionary<string, object>>();
            return Serialize(d);
        }

        static string Serialize(object value)
        {
            return JsonSerializer.Serialize(value, jsonOutput);
        }

        // ---- 釋義 HTML 渲染 ----

        static string RenderGlossary(JsonElement glossary)
        {
            StringBuilder sb = new StringBuilder();
            RenderContent(glossary, sb, 0);
            return sb.ToString();
        }

        static string AsString(JsonElement value)
        {
            return value.ValueKind == JsonValueKind.String ? value.GetString() : null;
        }

        /// <summary>取得物件屬性；不是物件或沒有此屬性時回傳 null。</summary>
        static JsonElement? GetValue(JsonElement? d, string key)
        {
            JsonElement value;
            if (d.HasValue && d.Value.ValueKind == JsonValueKind.Object &&
                d.Value.TryGetProperty(key, out value) && value.ValueKind != JsonValueKind.Null)
                return value;
            return null;
        }

        static string GetString(JsonElement? d, string key)
        {
            JsonElement? value = GetValue(d, key);
            return value.HasValue ? value.Value.ToString() : "";
        }

        static void RenderContent(JsonElement? content, StringBuilder sb, int depth)
        {
            if (!content.HasValue || depth > 40) return;
            JsonElement d = content.Value;

            switch (d.ValueKind)
            {
                case JsonValueKind.Null:
                    return;
                case JsonValueKind.String:
                    sb.Append(Escape(d.GetString()));
                    return;
                case JsonValueKind.Array:
                    foreach (JsonElement item in d.EnumerateArray()) RenderContent(item, sb, depth + 1);
                    return;
                case JsonValueKind.Object:
                    break;
                default:
                    sb.Append(Escape(d.ToString()));
                    return;
            }

            string type = GetString(d, "type");
            if (type == "structured-content")
            {
                RenderContent(GetValue(d, "content"), sb, depth + 1);
                return;
            }
            if (type == "image")
            {
                sb.Append("<span class=\"dict-image\">[image]</span>");
                return;
            }
            if (type == "text")
            {
                RenderContent(GetValue(d, "content") ?? GetValue(d, "text"), sb, depth + 1);
                return;
            }

            string tag = GetString(d, "tag");
            if (string.IsNullOrEmpty(tag))
            {
                RenderContent(GetValue(d, "content") ?? GetValue(d, "text"), sb, depth + 1);
                return;
            }

            tag = tag.ToLowerInvariant();
            if (tag == "a")
            {
                sb.Append("<span class=\"dict-link\">");
                RenderContent(GetValue(d, "content"), sb, depth + 1);
                sb.Append("</span>");
                return;
            }
            if (tag == "img")
            {
                sb.Append("<span class=\"dict-image\">[image]</span>");
                return;
            }
            if (!AllowedTags.Contains(tag))
            {
                RenderContent(GetValue(d, "content"), sb, depth + 1);
                return;
            }

            sb.Append('<').Append(tag);

            JsonElement? data = GetValue(d, "data");
            if (data.HasValue)
            {
                string cls = GetString(data, "class");
                if (!string.IsNullOrEmpty(cls))
                {
                    sb.Append(" class=\"").Append(Escape(cls)).Append('"');
                    sb.Append(" data-sc-class=\"").Append(Escape(cls)).Append('"');
                }
                string style = GetString(data, "style");
                if (!string.IsNullOrEmpty(style) && IsSafeStyle(style))
                    sb.Append(" style=\"").Append(Escape(style)).Append('"');
            }

            string lang = GetString(d, "lang");
            if (!string.IsNullOrEmpty(lang))
                sb.Append(" lang=\"").Append(Escape(lang)).Append('"');

            string title = GetString(d, "title");
            if (!string.IsNullOrEmpty(title))
                sb.Append(" title=\"").Append(Escape(title)).Append('"');

            sb.Append('>');

            if (tag == "br" || tag == "hr")
                return;

            RenderContent(GetValue(d, "content"), sb, depth + 1);
            sb.Append("</").Append(tag).Append('>');
        }

        static bool IsSafeStyle(string style)
        {
            if (string.IsNullOrEmpty(style)) return false;
            string lower = style.ToLowerInvariant();
            if (lower.Contains("expression") || lower.Contains("javascript:") ||
                lower.Contains("url(") || lower.Contains("@import"))
                return false;
            return true;
        }

        static string Escape(string value)
        {
            if (string.IsNullOrEmpty(value)) return "";
            StringBuilder sb = new StringBuilder(value.Length + 8);
            foreach (char c in value)
            {
                switch (c)
                {
                    case '&': sb.Append("&amp;"); break;
                    case '<': sb.Append("&lt;"); break;
                    case '>': sb.Append("&gt;"); break;
                    case '"': sb.Append("&quot;"); break;
                    case '\'': sb.Append("&#39;"); break;
                    default: sb.Append(c); break;
                }
            }
            return sb.ToString();
        }
    }
}
