using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace ArtCore.Browser.Core
{
    [Flags]
    public enum ResType
    {
        None = 0, Other = 1, Script = 2, Image = 4, Stylesheet = 8, Object = 16, XmlHttpRequest = 32,
        Subdocument = 64, Ping = 128, Media = 256, Font = 512, WebSocket = 1024, Document = 2048,
        AllRequests = Other | Script | Image | Stylesheet | Object | XmlHttpRequest | Subdocument | Ping | Media | Font | WebSocket,
    }

    /// <summary>One network rule of an Adblock Plus style list (EasyList, AdGuard, uBlock lists).</summary>
    public sealed class NetRule
    {
        public bool Exception, Important, MatchCase, HostAnchor, StartAnchor, EndAnchor;
        public string[] Segments = new string[0];
        public Regex? Regex;
        public ResType Types = ResType.AllRequests;
        public bool? ThirdParty;
        public string[]? IncDomains, ExcDomains;
        /// <summary>Exception switches for whole pages: $document, $elemhide, $generichide.</summary>
        public bool DocumentAllow, ElemHide, GenericHide;
    }

    /// <summary>The ad blocker: network rules (block / allow requests) and element hiding (CSS).
    /// Built once from the filter lists, then read from any thread.</summary>
    public sealed class FilterEngine
    {
        readonly HashSet<string> _blockHosts = new HashSet<string>(StringComparer.Ordinal);
        readonly HashSet<string> _allowHosts = new HashSet<string>(StringComparer.Ordinal);
        readonly Dictionary<string, List<NetRule>> _block = new Dictionary<string, List<NetRule>>(StringComparer.Ordinal);
        readonly Dictionary<string, List<NetRule>> _allow = new Dictionary<string, List<NetRule>>(StringComparer.Ordinal);
        readonly List<NetRule> _blockAny = new List<NetRule>();
        readonly List<NetRule> _allowAny = new List<NetRule>();
        readonly List<NetRule> _pageSwitches = new List<NetRule>();

        readonly List<string> _generic = new List<string>();
        readonly HashSet<string> _genericSet = new HashSet<string>(StringComparer.Ordinal);
        readonly HashSet<string> _globalUnhide = new HashSet<string>(StringComparer.Ordinal);
        readonly Dictionary<string, List<string>> _specific = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        readonly Dictionary<string, HashSet<string>> _unhide = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);

        public int NetworkRules { get; private set; }
        public int CosmeticRules { get; private set; }
        public int Skipped { get; private set; }

        public static readonly FilterEngine Empty = new FilterEngine();

        // ------------------------------------------------------------------ building

        public static FilterEngine Build(IEnumerable<string> listTexts)
        {
            var e = new FilterEngine();
            foreach (var text in listTexts)
            {
                if (string.IsNullOrEmpty(text)) continue;
                using (var r = new StringReader(text)) e.AddLines(r);
            }
            e.Compact();
            return e;
        }

        public void AddLines(TextReader r)
        {
            string? line;
            while ((line = r.ReadLine()) != null) AddLine(line);
        }

        /// <summary>The rules are all there: the lists give back the room kept for more.</summary>
        public void Compact()
        {
            foreach (var map in new[] { _block, _allow }) foreach (var l in map.Values) l.TrimExcess();
            foreach (var l in _specific.Values) l.TrimExcess();
            foreach (var s in _unhide.Values) s.TrimExcess();
            foreach (var l in new[] { _blockAny, _allowAny, _pageSwitches }) l.TrimExcess();
            foreach (var s in new[] { _blockHosts, _allowHosts, _genericSet, _globalUnhide }) s.TrimExcess();
            _generic.TrimExcess();
            _names = new Dictionary<string, string>();
        }

        // the same site stands in thousands of rules: one string for all of them
        Dictionary<string, string> _names = new Dictionary<string, string>(StringComparer.Ordinal);

        void Share(string[]? names)
        {
            if (names == null) return;
            for (int i = 0; i < names.Length; i++)
                if (_names.TryGetValue(names[i], out var n)) names[i] = n; else _names[names[i]] = names[i];
        }

        public void AddLine(string line)
        {
            line = line.Trim();
            if (line.Length == 0 || line[0] == '!' || line[0] == '[') return;
            if (line.StartsWith("# ") || line == "#") return;   // hosts-file style comments
            int hash = CosmeticSeparator(line, out var sepLen, out var isUnhide);
            if (hash >= 0)
            {
                AddCosmetic(line.Substring(0, hash), line.Substring(hash + sepLen), isUnhide);
                return;
            }
            if (hash == -2) { Skipped++; return; }
            var rule = ParseNet(line);
            if (rule == null) { Skipped++; return; }
            AddNet(rule);
        }

        /// <summary>Position of "##" or "#@#" (element hiding); other "#…#" kinds are not supported (-1).</summary>
        static int CosmeticSeparator(string line, out int len, out bool unhide)
        {
            len = 0;
            unhide = false;
            int i = line.IndexOf('#');
            while (i >= 0 && i < line.Length - 1)
            {
                if (line[i + 1] == '#') { len = 2; return i; }
                if (line[i + 1] == '@' && i + 2 < line.Length && line[i + 2] == '#') { len = 3; unhide = true; return i; }
                if (line[i + 1] == '?' || line[i + 1] == '$' || line[i + 1] == '%' || line[i + 1] == '@')
                {
                    len = -1;
                    return -2;  // procedural / CSS injection / scriptlet: skipped by the caller
                }
                i = line.IndexOf('#', i + 1);
            }
            return -1;
        }

        static readonly string[] UnsupportedSelectorParts =
        {
            ":-abp-", ":has-text(", ":contains(", ":xpath(", ":upward(", ":matches-css", ":style(", ":remove(",
            ":watch-attr(", ":min-text-length(", ":matches-path(", ":matches-attr(", ":matches-prop(", ":others(",
            ":nth-ancestor(", ":remove-attr(", ":remove-class(", "+js(", ":if(", ":if-not(", ":-ext-",
        };

        void AddCosmetic(string domains, string selector, bool unhide)
        {
            selector = selector.Trim();
            if (selector.Length == 0 || selector[0] == '^' || selector[0] == '+' || selector.IndexOf('{') >= 0) { Skipped++; return; }
            foreach (var p in UnsupportedSelectorParts)
                if (selector.IndexOf(p, StringComparison.Ordinal) >= 0) { Skipped++; return; }
            var inc = new List<string>();
            var exc = new List<string>();
            foreach (var d0 in domains.Split(','))
            {
                var d = d0.Trim().ToLowerInvariant();
                if (d.Length == 0) continue;
                if (d[0] == '~') exc.Add(d.Substring(1));
                else inc.Add(d);
            }
            CosmeticRules++;
            if (unhide)
            {
                if (inc.Count == 0) _globalUnhide.Add(selector);
                foreach (var d in inc) Add(_unhide, d, selector);
                return;
            }
            if (inc.Count == 0)
            {
                if (_genericSet.Add(selector)) _generic.Add(selector);
                foreach (var d in exc) Add(_unhide, d, selector);
                return;
            }
            foreach (var d in inc) AddList(_specific, d, selector);
            foreach (var d in exc) Add(_unhide, d, selector);
        }

        static void Add(Dictionary<string, HashSet<string>> map, string key, string value)
        {
            if (!map.TryGetValue(key, out var set)) map[key] = set = new HashSet<string>(StringComparer.Ordinal);
            set.Add(value);
        }

        static void AddList(Dictionary<string, List<string>> map, string key, string value)
        {
            if (!map.TryGetValue(key, out var list)) map[key] = list = new List<string>();
            if (!list.Contains(value)) list.Add(value);
        }

        static readonly Regex HostsLine = new Regex(@"^(?:0\.0\.0\.0|127\.0\.0\.1|::1?)\s+([a-z0-9][a-z0-9.\-_]*)\s*(?:#.*)?$",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        public static NetRule? ParseNet(string line)
        {
            var rule = new NetRule();
            var m = HostsLine.Match(line);
            if (m.Success)
            {
                var h = m.Groups[1].Value.ToLowerInvariant();
                if (h == "localhost" || h == "0.0.0.0" || h.IndexOf('.') < 0) return null;
                line = "||" + h + "^";
            }
            if (line.StartsWith("@@")) { rule.Exception = true; line = line.Substring(2); }

            // options after the last $ (a $ inside a /regex/ is part of the pattern)
            string pattern = line, options = "";
            int dollar = line.LastIndexOf('$');
            if (dollar >= 0 && !(line.StartsWith("/") && line.EndsWith("/")))
            {
                var opt = line.Substring(dollar + 1);
                if (opt.Length == 0 || !Regex.IsMatch(opt, @"^[\w~\-=|.,*/:\[\]^ ]+$")) return null;
                pattern = line.Substring(0, dollar);
                options = opt;
            }
            if (options.Length > 0 && !ParseOptions(rule, options)) return null;

            if (pattern.Length > 2 && pattern.StartsWith("/") && pattern.EndsWith("/"))
            {
                try
                {
                    rule.Regex = new Regex(pattern.Substring(1, pattern.Length - 2),
                        (rule.MatchCase ? RegexOptions.None : RegexOptions.IgnoreCase) | RegexOptions.CultureInvariant,
                        TimeSpan.FromMilliseconds(30));
                }
                catch (ArgumentException) { return null; }
                return rule;
            }

            if (pattern.StartsWith("||")) { rule.HostAnchor = true; pattern = pattern.Substring(2); }
            else if (pattern.StartsWith("|")) { rule.StartAnchor = true; pattern = pattern.Substring(1); }
            if (pattern.EndsWith("|")) { rule.EndAnchor = true; pattern = pattern.Substring(0, pattern.Length - 1); }
            while (pattern.StartsWith("*")) { pattern = pattern.Substring(1); rule.StartAnchor = false; rule.HostAnchor = false; }
            while (pattern.EndsWith("*")) { pattern = pattern.Substring(0, pattern.Length - 1); rule.EndAnchor = false; }
            if (!rule.MatchCase) pattern = pattern.ToLowerInvariant();
            if (pattern.Length == 0 && rule.IncDomains == null && rule.Types == ResType.AllRequests && !rule.ThirdParty.HasValue
                && !rule.DocumentAllow && !rule.ElemHide && !rule.GenericHide)
                return null;   // would match every request on every site
            rule.Segments = pattern.Split('*');
            return rule;
        }

        static bool ParseOptions(NetRule r, string options)
        {
            ResType inc = ResType.None, exc = ResType.None;
            bool onlyDocumentLike = false;
            foreach (var o0 in options.Split(','))
            {
                var o = o0.Trim();
                if (o.Length == 0) continue;
                bool neg = o[0] == '~';
                var name = (neg ? o.Substring(1) : o).ToLowerInvariant();
                string? value = null;
                int eq = name.IndexOf('=');
                if (eq >= 0) { value = o.Substring(o.IndexOf('=') + 1); name = name.Substring(0, eq); }
                switch (name)
                {
                    case "third-party": case "3p": r.ThirdParty = !neg; break;
                    case "first-party": case "1p": r.ThirdParty = neg; break;
                    case "match-case": r.MatchCase = true; break;
                    case "important": r.Important = true; break;
                    case "domain": case "from":
                        if (value == null) return false;
                        var i = new List<string>();
                        var x = new List<string>();
                        foreach (var d0 in value.Split('|'))
                        {
                            var d = d0.Trim().ToLowerInvariant();
                            if (d.Length == 0) continue;
                            if (d.EndsWith(".*")) return false;  // entity domains (google.*) are not supported
                            if (d[0] == '~') x.Add(d.Substring(1)); else i.Add(d);
                        }
                        if (i.Count > 0) r.IncDomains = i.ToArray();
                        if (x.Count > 0) r.ExcDomains = x.ToArray();
                        break;
                    case "document": case "doc":
                        if (r.Exception) r.DocumentAllow = true; else return false;
                        onlyDocumentLike = true;
                        break;
                    case "elemhide": case "ehide":
                        if (!r.Exception) return false;
                        r.ElemHide = true; onlyDocumentLike = true; break;
                    case "generichide": case "ghide":
                        if (!r.Exception) return false;
                        r.GenericHide = true; onlyDocumentLike = true; break;
                    case "specifichide": case "shide": case "genericblock": case "collapse": case "_": case "badfilter-ignored":
                        if (name == "specifichide" || name == "shide") return false;
                        break;
                    case "all": break;
                    case "popup": return false;
                    default:
                        var t = TypeOf(name);
                        if (t == ResType.None) return false;   // redirect=, csp=, removeparam=… change the request: not supported
                        if (neg) exc |= t; else inc |= t;
                        break;
                }
            }
            if (inc != ResType.None) r.Types = inc;
            if (exc != ResType.None) r.Types = (inc != ResType.None ? inc : ResType.AllRequests) & ~exc;
            if (onlyDocumentLike && inc == ResType.None) r.Types = ResType.None;
            return true;
        }

        static ResType TypeOf(string name)
        {
            switch (name)
            {
                case "script": return ResType.Script;
                case "image": return ResType.Image;
                case "stylesheet": case "css": return ResType.Stylesheet;
                case "object": case "object-subrequest": return ResType.Object;
                case "xmlhttprequest": case "xhr": return ResType.XmlHttpRequest;
                case "subdocument": case "frame": return ResType.Subdocument;
                case "ping": case "beacon": return ResType.Ping;
                case "media": return ResType.Media;
                case "font": return ResType.Font;
                case "websocket": return ResType.WebSocket;
                case "other": return ResType.Other;
                default: return ResType.None;
            }
        }

        static readonly Regex PlainHost = new Regex(@"^[a-z0-9][a-z0-9.\-_]*\.[a-z0-9\-]+\^?$", RegexOptions.CultureInvariant);

        void AddNet(NetRule r)
        {
            NetworkRules++;
            Share(r.IncDomains);
            Share(r.ExcDomains);
            if (r.DocumentAllow || r.ElemHide || r.GenericHide) _pageSwitches.Add(r);
            if (r.Types == ResType.None) return;
            if (r.Regex == null && r.HostAnchor && !r.EndAnchor && r.Segments.Length == 1 && PlainHost.IsMatch(r.Segments[0])
                && r.Types == ResType.AllRequests && !r.ThirdParty.HasValue && r.IncDomains == null && r.ExcDomains == null
                && !r.Important && !r.MatchCase)
            {
                (r.Exception ? _allowHosts : _blockHosts).Add(r.Segments[0].TrimEnd('^'));
                return;
            }
            var token = r.Regex == null ? BestToken(r) : null;
            if (token == null) (r.Exception ? _allowAny : _blockAny).Add(r);
            else
            {
                var map = r.Exception ? _allow : _block;
                if (!map.TryGetValue(token, out var list)) map[token] = list = new List<NetRule>();
                list.Add(r);
            }
        }

        /// <summary>The longest run of letters/digits that has to appear whole in a matching address.</summary>
        static string? BestToken(NetRule r)
        {
            string? best = null;
            for (int s = 0; s < r.Segments.Length; s++)
            {
                var seg = r.Segments[s].ToLowerInvariant();
                int i = 0;
                while (i < seg.Length)
                {
                    if (!IsTokenChar(seg[i])) { i++; continue; }
                    int start = i;
                    while (i < seg.Length && IsTokenChar(seg[i])) i++;
                    bool leftOk = start > 0 || (s == 0 && (r.HostAnchor || r.StartAnchor));
                    bool rightOk = i < seg.Length || (s == r.Segments.Length - 1 && r.EndAnchor);
                    // after "||" the token starts a host label; the left side is fine
                    if (leftOk && rightOk && i - start >= 2 && (best == null || i - start > best.Length))
                        best = seg.Substring(start, i - start);
                }
            }
            return best;
        }

        static bool IsTokenChar(char c) => (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '%';

        // ------------------------------------------------------------------ matching

        public sealed class Result
        {
            public bool Blocked;
            public NetRule? Rule;
            public static readonly Result No = new Result();
        }

        /// <summary>Should this request be blocked? pageUrl is the address of the tab (the first party).</summary>
        public Result Check(string url, string pageUrl, ResType type)
        {
            if (string.IsNullOrEmpty(url) || !(url.StartsWith("http", StringComparison.OrdinalIgnoreCase)
                                               || url.StartsWith("ws", StringComparison.OrdinalIgnoreCase)))
                return Result.No;
            var lower = url.ToLowerInvariant();
            HostSpan(lower, out var hs, out var he);
            if (he <= hs) return Result.No;
            var host = lower.Substring(hs, he - hs);
            var pageHost = HostOnly(pageUrl);
            if (PageSwitch(pageUrl, s => s.DocumentAllow)) return Result.No;
            bool third = DomainUtil.IsThirdParty(host, pageHost);

            var tokens = Tokens(lower);
            NetRule? hit = null;
            if (HostInSet(_blockHosts, host)) hit = HostRule;
            if (hit == null) hit = Find(_block, _blockAny, tokens, url, lower, hs, he, type, third, pageHost);
            if (hit == null) return Result.No;
            if (!hit.Important)
            {
                if (HostInSet(_allowHosts, host)) return Result.No;
                if (Find(_allow, _allowAny, tokens, url, lower, hs, he, type, third, pageHost) != null) return Result.No;
            }
            return new Result { Blocked = true, Rule = hit };
        }

        static readonly NetRule HostRule = new NetRule();

        static bool HostInSet(HashSet<string> set, string host)
        {
            if (set.Count == 0) return false;
            var h = host;
            while (true)
            {
                if (set.Contains(h)) return true;
                int dot = h.IndexOf('.');
                if (dot < 0) return false;
                h = h.Substring(dot + 1);
                if (h.IndexOf('.') < 0) return false;    // never a bare top-level domain
            }
        }

        static NetRule? Find(Dictionary<string, List<NetRule>> map, List<NetRule> any, List<string> tokens, string url, string lower,
                             int hs, int he, ResType type, bool third, string pageHost)
        {
            foreach (var t in tokens)
            {
                if (!map.TryGetValue(t, out var list)) continue;
                foreach (var r in list)
                    if (Applies(r, type, third, pageHost) && Matches(r, r.MatchCase ? url : lower, hs, he)) return r;
            }
            foreach (var r in any)
                if (Applies(r, type, third, pageHost) && Matches(r, r.MatchCase ? url : lower, hs, he)) return r;
            return null;
        }

        static bool Applies(NetRule r, ResType type, bool third, string pageHost)
        {
            if ((r.Types & type) == 0) return false;
            if (r.ThirdParty.HasValue && r.ThirdParty.Value != third) return false;
            return DomainsApply(r, pageHost);
        }

        static bool DomainsApply(NetRule r, string pageHost)
        {
            if (r.ExcDomains != null)
                foreach (var d in r.ExcDomains)
                    if (DomainUtil.IsSubdomainOf(pageHost, d)) return false;
            if (r.IncDomains != null)
            {
                foreach (var d in r.IncDomains)
                    if (DomainUtil.IsSubdomainOf(pageHost, d)) return true;
                return false;
            }
            return true;
        }

        static List<string> Tokens(string s)
        {
            var r = new List<string>();
            int i = 0;
            while (i < s.Length)
            {
                if (!IsTokenChar(s[i])) { i++; continue; }
                int start = i;
                while (i < s.Length && IsTokenChar(s[i])) i++;
                if (i - start >= 2) r.Add(s.Substring(start, i - start));
            }
            return r;
        }

        static void HostSpan(string url, out int start, out int end)
        {
            start = url.IndexOf("://", StringComparison.Ordinal);
            if (start < 0) { start = end = 0; return; }
            start += 3;
            end = start;
            while (end < url.Length && url[end] != '/' && url[end] != '?' && url[end] != '#' && url[end] != ':') end++;
            int at = url.LastIndexOf('@', end - 1, end - start);
            if (at >= start) start = at + 1;
        }

        static string HostOnly(string url)
        {
            var l = (url ?? "").ToLowerInvariant();
            HostSpan(l, out var s, out var e);
            return e > s ? l.Substring(s, e - s) : "";
        }

        public static bool Matches(NetRule r, string url, int hs, int he)
        {
            if (r.Regex != null)
            {
                try { return r.Regex.IsMatch(url); }
                catch (RegexMatchTimeoutException) { return false; }
            }
            if (r.HostAnchor)
            {
                for (int p = hs; p < he; p++)
                    if ((p == hs || url[p - 1] == '.') && Glob(r.Segments, url, p, true, r.EndAnchor)) return true;
                return false;
            }
            return Glob(r.Segments, url, 0, r.StartAnchor, r.EndAnchor);
        }

        static bool Glob(string[] segs, string s, int pos, bool anchoredFirst, bool endAnchor)
        {
            int n = segs.Length;
            for (int i = 0; i < n; i++)
            {
                var seg = segs[i];
                bool last = i == n - 1;
                if (i == 0 && anchoredFirst)
                {
                    int e = SegAt(seg, s, pos);
                    if (e < 0) return false;
                    if (last && endAnchor && e != s.Length) return false;
                    pos = e;
                    continue;
                }
                if (seg.Length == 0) continue;
                if (last && endAnchor)
                {
                    for (int p = Math.Max(pos, s.Length - seg.Length); p >= pos; p--)
                        if (SegAt(seg, s, p) == s.Length) return true;
                    return false;
                }
                int found = -1;
                for (int p = pos; p <= s.Length; p++)
                {
                    if (seg[0] != '^' && (p >= s.Length || s[p] != seg[0])) continue;
                    int e = SegAt(seg, s, p);
                    if (e >= 0) { found = e; break; }
                }
                if (found < 0) return false;
                pos = found;
            }
            return true;
        }

        /// <summary>End position of seg matched exactly at p (-1: no match). ^ is a separator or the end.</summary>
        static int SegAt(string seg, string s, int p)
        {
            for (int j = 0; j < seg.Length; j++)
            {
                char c = seg[j];
                if (c == '^')
                {
                    if (p == s.Length) continue;
                    if (!IsSeparator(s[p])) return -1;
                    p++;
                }
                else
                {
                    if (p >= s.Length || s[p] != c) return -1;
                    p++;
                }
            }
            return p;
        }

        static bool IsSeparator(char c) =>
            !(char.IsLetterOrDigit(c) || c == '_' || c == '-' || c == '.' || c == '%');

        bool PageSwitch(string pageUrl, Func<NetRule, bool> which)
        {
            if (_pageSwitches.Count == 0 || string.IsNullOrEmpty(pageUrl)) return false;
            var lower = pageUrl.ToLowerInvariant();
            HostSpan(lower, out var hs, out var he);
            var host = he > hs ? lower.Substring(hs, he - hs) : "";
            foreach (var r in _pageSwitches)
                if (which(r) && DomainsApply(r, host) && Matches(r, r.MatchCase ? pageUrl : lower, hs, he)) return true;
            return false;
        }

        /// <summary>The page is allowed by an @@…$document rule (all blocking off).</summary>
        public bool IsPageAllowed(string pageUrl) => PageSwitch(pageUrl, r => r.DocumentAllow);

        // ------------------------------------------------------------------ element hiding

        public int GenericCount => _generic.Count;

        /// <summary>The generic selectors (for every site) that are not switched off everywhere.</summary>
        public List<string> GenericSelectors() => _generic.Where(s => !_globalUnhide.Contains(s)).ToList();

        /// <summary>Generic selectors switched off on some sites: domain → selectors (the script skips them there).</summary>
        public Dictionary<string, List<string>> GenericExceptions()
        {
            var r = new Dictionary<string, List<string>>(StringComparer.Ordinal);
            foreach (var kv in _unhide)
            {
                var l = kv.Value.Where(s => _genericSet.Contains(s)).ToList();
                if (l.Count > 0) r[kv.Key] = l;
            }
            return r;
        }

        /// <summary>Sites with "@@||site^$generichide" or "$elemhide": no generic hiding there.</summary>
        public List<string> NoGenericHideHosts()
        {
            var r = new List<string>();
            foreach (var s in _pageSwitches)
                if ((s.GenericHide || s.ElemHide || s.DocumentAllow) && s.HostAnchor && s.Segments.Length == 1)
                {
                    var h = s.Segments[0].TrimEnd('^', '/');
                    if (PlainHost.IsMatch(h)) r.Add(h);
                }
            return r;
        }

        /// <summary>Selectors only for this site (and its parent domains), minus the ones it switches off.</summary>
        public List<string> SpecificSelectors(string pageUrl)
        {
            var r = new List<string>();
            if (PageSwitch(pageUrl, s => s.ElemHide || s.DocumentAllow)) return r;
            var host = HostOnly(pageUrl);
            if (host.Length == 0) return r;
            var off = new HashSet<string>(_globalUnhide, StringComparer.Ordinal);
            var h = host;
            var chain = new List<string>();
            while (true)
            {
                chain.Add(h);
                int dot = h.IndexOf('.');
                if (dot < 0) break;
                h = h.Substring(dot + 1);
            }
            foreach (var d in chain)
                if (_unhide.TryGetValue(d, out var u)) off.UnionWith(u);
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var d in chain)
                if (_specific.TryGetValue(d, out var list))
                    foreach (var sel in list)
                        if (!off.Contains(sel) && seen.Add(sel)) r.Add(sel);
            return r;
        }

        /// <summary>CSS that hides the selectors; one rule each so a selector Chromium does not know spoils nothing else.</summary>
        public static string Css(IEnumerable<string> selectors)
        {
            var sb = new StringBuilder();
            foreach (var s in selectors) sb.Append(s).Append("{display:none!important}\n");
            return sb.ToString();
        }

        /// <summary>The script that every page and frame runs at its start: the generic hiding style,
        /// except on allowed sites and where the lists switch selectors off.</summary>
        public string DocumentStartScript(IEnumerable<string> allowedSites)
        {
            var sel = GenericSelectors();
            var off = new List<string>(NoGenericHideHosts());
            off.AddRange(allowedSites.Select(s => s.ToLowerInvariant()));
            var idx = new Dictionary<string, int>(StringComparer.Ordinal);
            for (int i = 0; i < sel.Count; i++) idx[sel[i]] = i;
            var exc = new Dictionary<string, List<int>>(StringComparer.Ordinal);
            foreach (var kv in GenericExceptions())
            {
                var l = new List<int>();
                foreach (var s in kv.Value) if (idx.TryGetValue(s, out var i)) l.Add(i);
                if (l.Count > 0) exc[kv.Key] = l;
            }
            var sb = new StringBuilder();
            sb.Append("(function(){try{");
            sb.Append("var S=").Append(JsonSerializer.Serialize(string.Join("\n", sel))).Append(".split('\\n');");
            sb.Append("var OFF=").Append(JsonSerializer.Serialize(off)).Append(";");
            sb.Append("var EXC=").Append(JsonSerializer.Serialize(exc)).Append(";");
            sb.Append(@"var h=(location.hostname||'').toLowerCase();
function sub(d){return h===d||h.slice(-d.length-1)==='.'+d;}
for(var i=0;i<OFF.length;i++){if(sub(OFF[i]))return;}
var skip={};for(var d in EXC){if(sub(d)){var a=EXC[d];for(var j=0;j<a.length;j++)skip[a[j]]=1;}}
var out=[];for(var k=0;k<S.length;k++){if(S[k]&&!skip[k])out.push(S[k]+'{display:none!important}');}
if(!out.length)return;var css=out.join('\n');
function put(){var st=document.createElement('style');st.setAttribute('data-artcore','adblock');st.textContent=css;(document.head||document.documentElement).appendChild(st);}
if(document.documentElement)put();else document.addEventListener('readystatechange',put,{once:true});
}catch(e){}})();");
            return sb.ToString();
        }
    }

    /// <summary>The bundled list: works from the first start, before EasyList is downloaded.</summary>
    public static class BuiltInFilters
    {
        public const string Text = @"! ArtCore Browser built-in filters
||doubleclick.net^
||googlesyndication.com^
||googleadservices.com^
||adservice.google.com^
||pagead2.googlesyndication.com^
||googletagservices.com^
||adnxs.com^
||adsrvr.org^
||taboola.com^
||outbrain.com^
||criteo.com^
||criteo.net^
||rubiconproject.com^
||pubmatic.com^
||openx.net^
||amazon-adsystem.com^
||moatads.com^
||scorecardresearch.com^
||popads.net^
||propellerads.com^
||exoclick.com^
||adfox.ru^
||an.yandex.ru^
||yandexadexchange.net^
||ads.yandex.ru^
||mediametrics.ru^
||adriver.ru^
||betweendigital.com^
||youtube.com/api/stats/ads
||youtube.com/pagead/
||youtube.com/get_midroll_
||www.youtube.com/ptracking
##.adsbygoogle
##ins.adsbygoogle
##div[id^=""div-gpt-ad""]
##iframe[id^=""google_ads_iframe""]
##[id^=""yandex_rtb_""]
##.taboola
##[id^=""taboola-""]
##.OUTBRAIN
";
    }

    /// <summary>The script that skips YouTube video ads (they come from youtube.com itself, so the network rules miss them).</summary>
    public static class YouTubeAdSkipper
    {
        public const string Script = @"(function(){if(!/(^|\.)youtube\.com$/.test(location.hostname))return;
function tick(){try{
var p=document.querySelector('.html5-video-player');
if(p&&p.classList.contains('ad-showing')){var v=p.querySelector('video');if(v&&isFinite(v.duration)&&v.duration>0){v.muted=true;v.currentTime=v.duration;}}
var b=document.querySelector('.ytp-ad-skip-button,.ytp-ad-skip-button-modern,.ytp-skip-ad-button');if(b)b.click();
var o=document.querySelectorAll('.ytp-ad-overlay-close-button');for(var i=0;i<o.length;i++)o[i].click();
}catch(e){}}
setInterval(tick,300);})();";

        public const string Css = "ytd-ad-slot-renderer,ytd-in-feed-ad-layout-renderer,ytd-banner-promo-renderer,#player-ads,"
            + "ytd-promoted-sparkles-web-renderer,.ytd-display-ad-renderer,ytd-companion-slot-renderer,#masthead-ad,"
            + "ytd-rich-item-renderer:has(> #content > ytd-ad-slot-renderer){display:none!important}";
    }
}
