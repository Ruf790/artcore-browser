using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;
using ArtCore.Browser.Core;
using CefSharp;

namespace ArtCore.Browser
{
    /// <summary>One of the browser's own HTML pages (shell, flyout, dialog, new tab, settings):
    /// messages to it wait until the page said "ready".</summary>
    public sealed class WebUi
    {
        public static readonly JsonSerializerOptions Json = new JsonSerializerOptions
        {
            DefaultIgnoreCondition = JsonIgnoreCondition.Never,
            Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        };

        readonly IWebBrowser _b;
        readonly List<string> _queue = new List<string>();
        public bool Ready { get; private set; }

        public WebUi(IWebBrowser b) { _b = b; }

        public void Send(object message)
        {
            var js = "acb._recv(" + JsonSerializer.Serialize(message, Json) + ");";
            if (!Ready) { _queue.Add(js); return; }
            Run(js);
        }

        void Run(string js)
        {
            try { _b.ExecuteScriptAsync(js); }
            catch (Exception) { }
        }

        /// <summary>The page loaded (again): the init message first, then everything that waited.</summary>
        public void OnReady(object init)
        {
            Ready = true;
            Run("acb._recv(" + JsonSerializer.Serialize(init, Json) + ");");
            foreach (var js in _queue) Run(js);
            _queue.Clear();
        }

        public void Reset()
        {
            Ready = false;
            _queue.Clear();
        }

        /// <summary>All texts of the current language for the pages.</summary>
        public static Dictionary<string, string> Strings()
        {
            var d = new Dictionary<string, string>();
            foreach (var kv in Loc.All()) d[kv.Key] = Loc.T(kv.Key);
            return d;
        }

        public static string Str(JsonElement m, string name) =>
            m.ValueKind == JsonValueKind.Object && m.TryGetProperty(name, out var v) ? v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : v.ToString() : "";

        public static int Int(JsonElement m, string name, int def = 0) =>
            m.ValueKind == JsonValueKind.Object && m.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out var i) ? i : def;

        public static double Num(JsonElement m, string name) =>
            m.ValueKind == JsonValueKind.Object && m.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetDouble() : 0;

        public static bool Bool(JsonElement m, string name) =>
            m.ValueKind == JsonValueKind.Object && m.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.True;

        public static System.Windows.Rect Rect(JsonElement m)
        {
            if (m.ValueKind != JsonValueKind.Object || !m.TryGetProperty("rect", out var r) || r.ValueKind != JsonValueKind.Object) return System.Windows.Rect.Empty;
            return new System.Windows.Rect(Num(r, "x"), Num(r, "y"), Math.Max(0, Num(r, "w")), Math.Max(0, Num(r, "h")));
        }
    }
}
