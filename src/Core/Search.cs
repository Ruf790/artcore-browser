using System;
using System.Collections.Generic;
using System.Text.Json;

namespace ArtCore.Browser.Core
{
    public class SearchEngine
    {
        public string Id { get; set; } = "";
        public string Name { get; set; } = "";
        /// <summary>{0} is replaced by the escaped query.</summary>
        public string SearchUrl { get; set; } = "";
        /// <summary>OpenSearch JSON suggestions: ["query", ["s1", "s2", ...]].</summary>
        public string SuggestUrl { get; set; } = "";

        public string UrlFor(string query) => SearchUrl.Replace("{0}", Uri.EscapeDataString(query.Trim()));

        public string SuggestUrlFor(string query) =>
            SuggestUrl.Length == 0 ? "" : SuggestUrl.Replace("{0}", Uri.EscapeDataString(query.Trim()));
    }

    public static class SearchEngines
    {
        public static readonly SearchEngine[] All =
        {
            new SearchEngine { Id = "google", Name = "Google", SearchUrl = "https://www.google.com/search?q={0}",
                SuggestUrl = "https://suggestqueries.google.com/complete/search?client=firefox&q={0}" },
            new SearchEngine { Id = "bing", Name = "Bing", SearchUrl = "https://www.bing.com/search?q={0}",
                SuggestUrl = "https://api.bing.com/osjson.aspx?query={0}" },
            new SearchEngine { Id = "duckduckgo", Name = "DuckDuckGo", SearchUrl = "https://duckduckgo.com/?q={0}",
                SuggestUrl = "https://duckduckgo.com/ac/?q={0}&type=list" },
            new SearchEngine { Id = "yandex", Name = "Яндекс", SearchUrl = "https://yandex.ru/search/?text={0}",
                SuggestUrl = "https://suggest.yandex.ru/suggest-ff.cgi?part={0}" },
            new SearchEngine { Id = "brave", Name = "Brave Search", SearchUrl = "https://search.brave.com/search?q={0}",
                SuggestUrl = "https://search.brave.com/api/suggest?q={0}" },
        };

        public static SearchEngine? Find(string id)
        {
            foreach (var e in All) if (e.Id == id) return e;
            return null;
        }

        /// <summary>A user's own engine: a URL with %s or {0} where the query goes.</summary>
        public static SearchEngine Custom(string template) => new SearchEngine
        {
            Id = "custom", Name = HostOf(template), SearchUrl = template.Replace("%s", "{0}"),
        };

        public static bool IsValidTemplate(string template)
        {
            if (string.IsNullOrWhiteSpace(template)) return false;
            if (template.IndexOf("%s", StringComparison.Ordinal) < 0 && template.IndexOf("{0}", StringComparison.Ordinal) < 0) return false;
            return Uri.TryCreate(template.Replace("%s", "x").Replace("{0}", "x"), UriKind.Absolute, out var u)
                   && (u.Scheme == "http" || u.Scheme == "https");
        }

        static string HostOf(string url) =>
            Uri.TryCreate(url.Replace("%s", "x").Replace("{0}", "x"), UriKind.Absolute, out var u) ? u.Host : url;

        /// <summary>Reads an OpenSearch suggestions answer: ["query", ["a", "b"], ...].</summary>
        public static List<string> ParseSuggestions(string json, int max = 8)
        {
            var r = new List<string>();
            try
            {
                using (var doc = JsonDocument.Parse(json))
                {
                    var root = doc.RootElement;
                    if (root.ValueKind == JsonValueKind.Array && root.GetArrayLength() >= 2 && root[1].ValueKind == JsonValueKind.Array)
                    {
                        foreach (var s in root[1].EnumerateArray())
                        {
                            if (s.ValueKind != JsonValueKind.String) continue;
                            var v = s.GetString() ?? "";
                            if (v.Length > 0 && !r.Contains(v)) r.Add(v);
                            if (r.Count >= max) break;
                        }
                    }
                }
            }
            catch (JsonException) { }
            return r;
        }
    }
}
