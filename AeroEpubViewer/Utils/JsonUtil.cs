using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Nodes;

/// <summary>
/// System.Text.Json 版的 JavaScriptSerializer 替代品。
/// .NET 5+ 沒有 System.Web.Script.Serialization，這裡讓 DeserializeObject
/// 回傳跟舊 JavaScriptSerializer 相同的形狀（Dictionary&lt;string,object&gt;、
/// object[]、string、bool、數字），既有解析程式碼不用改寫。
/// </summary>
public static class JsonUtil
{
    static readonly JsonSerializerOptions options = new JsonSerializerOptions
    {
        // JavaScriptSerializer 也不會把非 ASCII 字元轉成 \uXXXX。
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    public static string Serialize(object value)
    {
        return JsonSerializer.Serialize(value, options);
    }

    public static object DeserializeObject(string json)
    {
        return ToObject(JsonNode.Parse(json));
    }

    static object ToObject(JsonNode node)
    {
        if (node == null) return null;
        if (node is JsonObject)
        {
            var d = new Dictionary<string, object>();
            foreach (KeyValuePair<string, JsonNode> p in (JsonObject)node)
                d[p.Key] = ToObject(p.Value);
            return d;
        }
        if (node is JsonArray)
        {
            var a = (JsonArray)node;
            var r = new object[a.Count];
            for (int i = 0; i < a.Count; i++)
                r[i] = ToObject(a[i]);
            return r;
        }
        var v = (JsonValue)node;
        if (v.TryGetValue(out string s)) return s;
        if (v.TryGetValue(out bool b)) return b;
        if (v.TryGetValue(out long l)) return l;
        if (v.TryGetValue(out double db)) return db;
        return v.ToString();
    }
}
