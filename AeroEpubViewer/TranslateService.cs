using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace AeroEpubViewer
{
    /// <summary>
    /// 透過使用者自行啟動的 llama.cpp（OpenAI 相容 API）做日文→繁體中文單句翻譯。
    /// 本程式不啟動、不打包 llama.cpp，也不負責下載模型。
    /// </summary>
    internal static class TranslateService
    {
        static readonly HttpClient client = new HttpClient();
        static readonly object sync = new object();
        static readonly Dictionary<string, string> cache = new Dictionary<string, string>();

        static TranslateService()
        {
            client.Timeout = TimeSpan.FromSeconds(60);
        }

        public static string Query(string text)
        {
            text = Normalize(text);
            if (text.Length == 0)
                return ResultJson("empty", text, "", "");

            string cached;
            lock (sync)
            {
                if (cache.TryGetValue(text, out cached))
                    return ResultJson("ok", text, cached, "");
            }

            string endpoint = GetEndpoint();
            if (endpoint.Length == 0)
                return ResultJson("offline", text, "", "TranslateApiUrl 是空的。");

            try
            {
                string translated = Translate(text, endpoint);
                lock (sync)
                {
                    if (cache.Count >= 200) cache.Clear();
                    cache[text] = translated;
                }
                return ResultJson("ok", text, translated, "");
            }
            catch (Exception e)
            {
                if (IsConnectionError(e))
                    return ResultJson("offline", text, "",
                        "無法連線到 llama.cpp：" + endpoint + "\n請先啟動 llama-server，或修改 TranslateApiUrl。");
                return ResultJson("error", text, "", TrimForMessage(e.Message));
            }
        }

        static string GetEndpoint()
        {
            string url = UserSettings.translateApiUrl;
            if (string.IsNullOrEmpty(url)) url = "http://127.0.0.1:8080";
            url = url.Trim();
            if (url.Length == 0) return "";
            if (!url.StartsWith("http://", StringComparison.OrdinalIgnoreCase) &&
                !url.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                url = "http://" + url;
            url = url.TrimEnd('/');
            if (url.EndsWith("/v1/chat/completions", StringComparison.OrdinalIgnoreCase))
                return url;
            return url + "/v1/chat/completions";
        }

        static string Translate(string text, string endpoint)
        {
            string systemText = UserSettings.translateSystem;
            if (string.IsNullOrEmpty(systemText))
                systemText = "你是一个轻小说翻译模型，可以流畅通顺地以日本轻小说的风格将日文翻译成繁体中文，并联系上下文正确使用人称代词，不擅自添加原文中没有的代词。";

            string userTemplate = UserSettings.translateUserTemplate;
            if (string.IsNullOrEmpty(userTemplate))
                userTemplate = "将下面的日文文本翻译成中文：{text}";
            string userText = userTemplate.Replace("{text}", text);

            Dictionary<string, object> system = new Dictionary<string, object>();
            system["role"] = "system";
            system["content"] = systemText;

            Dictionary<string, object> user = new Dictionary<string, object>();
            user["role"] = "user";
            user["content"] = userText;

            Dictionary<string, object> payload = new Dictionary<string, object>();
            payload["model"] = string.IsNullOrEmpty(UserSettings.translateModel) ? "local" : UserSettings.translateModel;
            payload["messages"] = new object[] { system, user };
            payload["temperature"] = 0.2;
            payload["max_tokens"] = 1024;
            payload["stream"] = false;

            JavaScriptSerializer serializer = new JavaScriptSerializer();
            serializer.MaxJsonLength = int.MaxValue;
            string body = serializer.Serialize(payload);

            // scheme handler 不是 UI 執行緒，但仍用 Task.Run 避免任何同步內容死鎖。
            using (StringContent content = new StringContent(body, Encoding.UTF8, "application/json"))
            using (HttpResponseMessage response = Task.Run(() => client.PostAsync(endpoint, content)).GetAwaiter().GetResult())
            {
                string responseText = Task.Run(() => response.Content.ReadAsStringAsync()).GetAwaiter().GetResult();

                if (!response.IsSuccessStatusCode)
                    throw new InvalidOperationException("llama.cpp 回應 " + (int)response.StatusCode + "：" + TrimForMessage(responseText));

                string translated = ParseTranslation(responseText, serializer);
                if (string.IsNullOrEmpty(translated))
                    throw new InvalidOperationException("llama.cpp 沒有回傳譯文。");
                return translated;
            }
        }

        static string ParseTranslation(string json, JavaScriptSerializer serializer)
        {
            object rootObject = serializer.DeserializeObject(json);
            Dictionary<string, object> root = rootObject as Dictionary<string, object>;
            object[] choices = GetValue(root, "choices") as object[];
            if (choices == null || choices.Length == 0) return "";

            Dictionary<string, object> choice = choices[0] as Dictionary<string, object>;
            Dictionary<string, object> message = GetValue(choice, "message") as Dictionary<string, object>;
            string content = GetString(message, "content");
            if (string.IsNullOrEmpty(content))
                content = GetString(choice, "text");
            return Clean(content);
        }

        static object GetValue(Dictionary<string, object> d, string key)
        {
            object value;
            return d != null && d.TryGetValue(key, out value) ? value : null;
        }

        static string GetString(Dictionary<string, object> d, string key)
        {
            object value = GetValue(d, key);
            return value == null ? "" : value.ToString();
        }

        static string Clean(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            text = text.Trim();
            if (text.Length >= 2)
            {
                char first = text[0];
                char last = text[text.Length - 1];
                if ((first == '"' && last == '"') || (first == '「' && last == '」') ||
                    (first == '『' && last == '』') || (first == '\'' && last == '\''))
                    text = text.Substring(1, text.Length - 2).Trim();
            }
            return text;
        }

        static bool IsConnectionError(Exception e)
        {
            if (e == null) return false;
            if (e is HttpRequestException || e is System.Net.WebException || e is TaskCanceledException ||
                e is TimeoutException || e is System.Net.Sockets.SocketException)
                return true;
            return IsConnectionError(e.InnerException);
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
                if (sb.Length >= 2000) break;
            }
            return sb.ToString().Trim();
        }

        static string TrimForMessage(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            text = text.Trim();
            return text.Length > 500 ? text.Substring(0, 500) + "…" : text;
        }

        static string ResultJson(string status, string text, string translation, string message)
        {
            Dictionary<string, object> d = new Dictionary<string, object>();
            d["status"] = status;
            d["text"] = text;
            d["translation"] = translation;
            d["message"] = message;
            JavaScriptSerializer serializer = new JavaScriptSerializer();
            serializer.MaxJsonLength = int.MaxValue;
            return serializer.Serialize(d);
        }
    }
}
