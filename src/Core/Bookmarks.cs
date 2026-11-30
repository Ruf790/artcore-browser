using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace ArtCore.Browser.Core
{
    public class BookmarkNode
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N");
        public string Title { get; set; } = "";
        /// <summary>null for a folder.</summary>
        public string? Url { get; set; }
        public List<BookmarkNode>? Children { get; set; }
        public DateTime Added { get; set; } = DateTime.UtcNow;
        /// <summary>Last change of the title, address or place (sync: the newer change wins).</summary>
        public DateTime Modified { get; set; }

        public bool IsFolder => Url == null;
        [System.Text.Json.Serialization.JsonIgnore] public DateTime Changed => Modified > Added ? Modified : Added;

        public static BookmarkNode Folder(string title) => new BookmarkNode { Title = title, Children = new List<BookmarkNode>() };
        public static BookmarkNode Link(string title, string url) => new BookmarkNode { Title = title, Url = url };
    }

    public class BookmarkData
    {
        public BookmarkNode Bar { get; set; } = BookmarkNode.Folder("bar");
        public BookmarkNode Other { get; set; } = BookmarkNode.Folder("other");
        /// <summary>Removed favorites (id → when), so a sync doesn't bring them back from another PC.</summary>
        public Dictionary<string, DateTime> Deleted { get; set; } = new Dictionary<string, DateTime>();
    }

    /// <summary>Favorites: the favorites bar and "Other favorites", folders inside both.</summary>
    public class BookmarkStore
    {
        public BookmarkData Data { get; private set; } = new BookmarkData();
        public event Action? Changed;
        readonly string? _path;

        public BookmarkStore(string? path = null)
        {
            _path = path;
            if (path != null) Data = JsonFile.Load<BookmarkData>(path);
            if (Data.Bar == null) Data.Bar = BookmarkNode.Folder("bar");
            if (Data.Other == null) Data.Other = BookmarkNode.Folder("other");
            if (Data.Bar.Children == null) Data.Bar.Children = new List<BookmarkNode>();
            if (Data.Other.Children == null) Data.Other.Children = new List<BookmarkNode>();
            if (Data.Deleted == null) Data.Deleted = new Dictionary<string, DateTime>();
        }

        public static BookmarkStore Open() => new BookmarkStore(AppPaths.DataFile("favorites.json"));

        public BookmarkNode Bar => Data.Bar;
        public BookmarkNode Other => Data.Other;

        public void Save()
        {
            if (_path != null) JsonFile.Save(_path, Data);
        }

        /// <summary>Saves and tells everyone (sync merges call it once after all changes).</summary>
        public void Touch()
        {
            Save();
            Changed?.Invoke();
        }

        public IEnumerable<BookmarkNode> AllLinks()
        {
            foreach (var n in Walk(Data.Bar)) if (!n.IsFolder) yield return n;
            foreach (var n in Walk(Data.Other)) if (!n.IsFolder) yield return n;
        }

        public IEnumerable<BookmarkNode> AllFolders()
        {
            foreach (var n in Walk(Data.Bar)) if (n.IsFolder) yield return n;
            foreach (var n in Walk(Data.Other)) if (n.IsFolder) yield return n;
        }

        public static IEnumerable<BookmarkNode> Walk(BookmarkNode root)
        {
            yield return root;
            if (root.Children == null) yield break;
            foreach (var c in root.Children)
                foreach (var n in Walk(c))
                    yield return n;
        }

        public BookmarkNode? FindByUrl(string url)
        {
            foreach (var n in AllLinks())
                if (string.Equals(n.Url, url, StringComparison.Ordinal)) return n;
            return null;
        }

        public bool IsBookmarked(string url) => !string.IsNullOrEmpty(url) && FindByUrl(url) != null;

        public BookmarkNode? ParentOf(BookmarkNode node)
        {
            foreach (var f in AllFolders())
                if (f.Children != null && f.Children.Contains(node)) return f;
            return null;
        }

        public BookmarkNode Add(string title, string url, BookmarkNode? folder = null)
        {
            var n = BookmarkNode.Link(string.IsNullOrWhiteSpace(title) ? UrlInput.TitleFallback(url) : title.Trim(), url);
            (folder ?? Data.Bar).Children!.Add(n);
            Touch();
            return n;
        }

        public BookmarkNode AddFolder(string title, BookmarkNode? parent = null)
        {
            var f = BookmarkNode.Folder(title);
            (parent ?? Data.Bar).Children!.Add(f);
            Touch();
            return f;
        }

        public void Remove(BookmarkNode node)
        {
            var p = ParentOf(node);
            if (p == null || node == Data.Bar || node == Data.Other) return;
            p.Children!.Remove(node);
            Forget(node);
            Touch();
        }

        public void RemoveUrl(string url)
        {
            var n = FindByUrl(url);
            while (n != null)
            {
                ParentOf(n)?.Children!.Remove(n);
                Forget(n);
                n = FindByUrl(url);
            }
            Touch();
        }

        /// <summary>Remembers that a favorite (and everything in it) was removed.</summary>
        public void Forget(BookmarkNode node)
        {
            var now = DateTime.UtcNow;
            foreach (var n in Walk(node)) Data.Deleted[n.Id] = now;
            foreach (var k in Data.Deleted.Where(kv => kv.Value < now.AddDays(-180)).Select(kv => kv.Key).ToList()) Data.Deleted.Remove(k);
        }

        public void Rename(BookmarkNode node, string title, string? url = null)
        {
            node.Title = title.Trim();
            if (!node.IsFolder && !string.IsNullOrWhiteSpace(url)) node.Url = url!.Trim();
            node.Modified = DateTime.UtcNow;
            Touch();
        }

        /// <summary>Moves node into folder at index (-1: at the end).</summary>
        public void Move(BookmarkNode node, BookmarkNode folder, int index = -1)
        {
            if (!folder.IsFolder || node == folder || IsInside(folder, node)) return;
            var p = ParentOf(node);
            if (p == null) return;
            int old = p.Children!.IndexOf(node);
            p.Children.RemoveAt(old);
            if (p == folder && index > old) index--;
            if (index < 0 || index > folder.Children!.Count) index = folder.Children!.Count;
            folder.Children.Insert(index, node);
            node.Modified = DateTime.UtcNow;
            Touch();
        }

        static bool IsInside(BookmarkNode node, BookmarkNode folder)
        {
            foreach (var n in Walk(folder)) if (n == node) return true;
            return false;
        }

        // ---------- import / export ----------

        /// <summary>Edge's / Chrome's "Bookmarks" file (JSON). Everything goes into a new folder on the favorites bar.</summary>
        public int ImportChromium(string json, string folderTitle)
        {
            int count = 0;
            var target = BookmarkNode.Folder(folderTitle);
            using (var doc = JsonDocument.Parse(json))
            {
                if (!doc.RootElement.TryGetProperty("roots", out var roots)) return 0;
                foreach (var key in new[] { "bookmark_bar", "other", "synced" })
                {
                    if (!roots.TryGetProperty(key, out var r)) continue;
                    var tmp = BookmarkNode.Folder("");
                    count += ReadChromium(r, tmp);
                    if (key == "bookmark_bar") target.Children!.AddRange(tmp.Children!);
                    else if (tmp.Children!.Count > 0)
                    {
                        var name = r.TryGetProperty("name", out var nm) ? nm.GetString() ?? key : key;
                        var sub = BookmarkNode.Folder(name);
                        sub.Children!.AddRange(tmp.Children);
                        target.Children!.Add(sub);
                    }
                }
            }
            return count > 0 ? AddImported(target) : 0;
        }

        static int ReadChromium(JsonElement folder, BookmarkNode into)
        {
            int count = 0;
            if (!folder.TryGetProperty("children", out var ch) || ch.ValueKind != JsonValueKind.Array) return 0;
            foreach (var c in ch.EnumerateArray())
            {
                var type = c.TryGetProperty("type", out var t) ? t.GetString() : "";
                var name = c.TryGetProperty("name", out var n) ? n.GetString() ?? "" : "";
                if (type == "url" && c.TryGetProperty("url", out var u))
                {
                    into.Children!.Add(BookmarkNode.Link(name, u.GetString() ?? ""));
                    count++;
                }
                else if (type == "folder")
                {
                    var f = BookmarkNode.Folder(name);
                    count += ReadChromium(c, f);
                    into.Children!.Add(f);
                }
            }
            return count;
        }

        /// <summary>A ready folder (an import) goes onto the favorites bar; the links already there in the same place aren't doubled.</summary>
        public int AddImported(BookmarkNode folder)
        {
            int n = Walk(folder).Count(x => !x.IsFolder);
            if (n == 0) return 0;
            var same = Data.Bar.Children!.FirstOrDefault(c => c.IsFolder && c.Title == folder.Title);
            if (same != null)
            {
                var have = new HashSet<string>(Walk(same).Where(x => !x.IsFolder).Select(x => x.Url!));
                if (Walk(folder).Where(x => !x.IsFolder).All(x => have.Contains(x.Url!))) return 0;   // imported before, nothing new
            }
            Data.Bar.Children!.Add(folder);
            Touch();
            return n;
        }

        /// <summary>The usual browser export format (Netscape bookmark HTML), readable by every browser.</summary>
        public string ExportHtml()
        {
            var sb = new StringBuilder();
            sb.Append("<!DOCTYPE NETSCAPE-Bookmark-file-1>\n<META HTTP-EQUIV=\"Content-Type\" CONTENT=\"text/html; charset=UTF-8\">\n");
            sb.Append("<TITLE>Bookmarks</TITLE>\n<H1>Bookmarks</H1>\n<DL><p>\n");
            sb.Append("    <DT><H3 PERSONAL_TOOLBAR_FOLDER=\"true\">").Append(Esc(Loc.T("fav.bar"))).Append("</H3>\n");
            WriteHtml(sb, Data.Bar, 1);
            foreach (var c in Data.Other.Children!) WriteNode(sb, c, 1);
            sb.Append("</DL><p>\n");
            return sb.ToString();
        }

        static void WriteHtml(StringBuilder sb, BookmarkNode folder, int depth)
        {
            var ind = new string(' ', depth * 4);
            sb.Append(ind).Append("<DL><p>\n");
            foreach (var c in folder.Children!) WriteNode(sb, c, depth + 1);
            sb.Append(ind).Append("</DL><p>\n");
        }

        static void WriteNode(StringBuilder sb, BookmarkNode n, int depth)
        {
            var ind = new string(' ', depth * 4);
            long secs = (long)(n.Added - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalSeconds;
            if (n.IsFolder)
            {
                sb.Append(ind).Append("<DT><H3 ADD_DATE=\"").Append(secs).Append("\">").Append(Esc(n.Title)).Append("</H3>\n");
                WriteHtml(sb, n, depth);
            }
            else
            {
                sb.Append(ind).Append("<DT><A HREF=\"").Append(Esc(n.Url!)).Append("\" ADD_DATE=\"").Append(secs).Append("\">")
                  .Append(Esc(n.Title)).Append("</A>\n");
            }
        }

        static string Esc(string s) => WebUtility.HtmlEncode(s);

        static readonly Regex HtmlToken = new Regex(
            @"<DL>|</DL>|<H3[^>]*>(?<folder>.*?)</H3>|<A\s[^>]*HREF=""(?<href>[^""]*)""[^>]*>(?<title>.*?)</A>",
            RegexOptions.IgnoreCase | RegexOptions.Singleline);

        /// <summary>Imports a bookmark HTML file into a new folder on the favorites bar.</summary>
        public int ImportHtml(string html, string folderTitle)
        {
            var target = BookmarkNode.Folder(folderTitle);
            var stack = new Stack<BookmarkNode>();
            BookmarkNode current = target;
            BookmarkNode? pendingFolder = null;
            int count = 0, depth = 0;
            foreach (Match m in HtmlToken.Matches(html))
            {
                var v = m.Value;
                if (v.StartsWith("<DL", StringComparison.OrdinalIgnoreCase))
                {
                    depth++;
                    if (depth == 1) continue;           // the outer list
                    stack.Push(current);
                    if (pendingFolder != null) { current = pendingFolder; pendingFolder = null; }
                }
                else if (v.StartsWith("</DL", StringComparison.OrdinalIgnoreCase))
                {
                    if (depth > 1 && stack.Count > 0) current = stack.Pop();
                    depth--;
                }
                else if (m.Groups["folder"].Success)
                {
                    pendingFolder = BookmarkNode.Folder(WebUtility.HtmlDecode(Strip(m.Groups["folder"].Value)));
                    current.Children!.Add(pendingFolder);
                }
                else if (m.Groups["href"].Success)
                {
                    var href = WebUtility.HtmlDecode(m.Groups["href"].Value);
                    if (href.StartsWith("place:", StringComparison.OrdinalIgnoreCase)) continue; // Firefox smart folders
                    current.Children!.Add(BookmarkNode.Link(WebUtility.HtmlDecode(Strip(m.Groups["title"].Value)), href));
                    count++;
                }
            }
            if (count > 0)
            {
                Data.Bar.Children!.Add(target);
                Touch();
            }
            return count;
        }

        static string Strip(string s) => Regex.Replace(s, "<[^>]+>", "").Trim();

        /// <summary>Edge's and Chrome's bookmark files on this PC (default profiles).</summary>
        public static List<KeyValuePair<string, string>> FindBrowserFiles()
        {
            var r = new List<KeyValuePair<string, string>>();
            var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            void Try(string name, string path)
            {
                if (File.Exists(path)) r.Add(new KeyValuePair<string, string>(name, path));
            }
            Try("Microsoft Edge", Path.Combine(local, "Microsoft", "Edge", "User Data", "Default", "Bookmarks"));
            Try("Google Chrome", Path.Combine(local, "Google", "Chrome", "User Data", "Default", "Bookmarks"));
            Try("Brave", Path.Combine(local, "BraveSoftware", "Brave-Browser", "User Data", "Default", "Bookmarks"));
            Try("Opera", Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Opera Software", "Opera Stable", "Bookmarks"));
            Try("Vivaldi", Path.Combine(local, "Vivaldi", "User Data", "Default", "Bookmarks"));
            Try("Yandex", Path.Combine(local, "Yandex", "YandexBrowser", "User Data", "Default", "Bookmarks"));
            return r;
        }
    }
}
