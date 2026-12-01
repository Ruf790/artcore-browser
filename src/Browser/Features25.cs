using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using ArtCore.Browser.Core;
using CefSharp;

namespace ArtCore.Browser
{
    /// <summary>2.5: the list under a field (logins, addresses, cards, what was typed before, a strong password), like Edge.</summary>
    public sealed partial class MainWindow
    {
        sealed class AfItem
        {
            public string type = "";     // login, genpw, address, card, hist, manage
            public string id = "";
            public string title = "";
            public string detail = "";
            public string icon = "";
            public string value = "";
            public bool del;
        }

        List<AfItem> _af = new List<AfItem>();
        int _afSel = -1;
        BrowserTab? _afTab;
        string _afKey = "";
        string _afKind = "";
        string _afPw = "";
        double _afW;
        System.Windows.Threading.DispatcherTimer? _afBlur;

        static readonly HashSet<string> AddressKinds = new HashSet<string> { "email", "phone" };

        public void OnField(BrowserTab t, JsonElement m)
        {
            if (t != Active || t.View == null) return;
            var s = App.Settings;
            var kind = WebUi.Str(m, "kind");
            var value = WebUi.Str(m, "value");
            var why = WebUi.Str(m, "why");
            var keys = m.TryGetProperty("key", out var k) && k.ValueKind == JsonValueKind.Array ? k.EnumerateArray().Select(x => x.GetString() ?? "").ToArray() : new string[3];
            var key = FormHistory.KeyOf(keys.ElementAtOrDefault(0) ?? "", keys.ElementAtOrDefault(1) ?? "", keys.ElementAtOrDefault(2) ?? "");
            _afBlur?.Stop();
            var list = new List<AfItem>();
            var origin = PasswordStore.OriginOf(t.DisplayUrl);
            // a value the user is typing narrows the list; a click on a filled field shows everything again
            var prefix = why == "input" ? value : "";

            if (kind == "user" || kind == "password")
            {
                if (s.Autofill)
                    foreach (var l in App.Passwords.For(t.DisplayUrl).Where(l => prefix.Length == 0 || l.User.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)))
                        list.Add(new AfItem { type = "login", id = l.Id, title = l.User.Length > 0 ? l.User : Loc.T("af.noUser"), detail = "••••••••", icon = "fa-key" });
            }
            if (kind == "newpassword" && s.SavePasswords && why != "input")
            {
                _afPw = PasswordTools.Generate(16, true);
                list.Add(new AfItem { type = "genpw", title = Loc.T("af.strong"), detail = _afPw, icon = "fa-wand-magic-sparkles" });
            }
            if (kind.StartsWith("cc-") && kind != "cc-csc" && s.SaveCards)
                foreach (var c in App.Cards.Data.Cards.OrderByDescending(x => x.Used))
                    list.Add(new AfItem { type = "card", id = c.Id, title = CardTools.Masked(c), detail = (c.Name + " " + CardTools.Expiry(c)).Trim(), icon = "fa-credit-card" });
            if (s.AddressFill && (kind == "text" || kind == "user" || AddressKinds.Contains(kind)))
            {
                var field = AddressField(kind, keys);
                if (field != null)
                    foreach (var a in s.Addresses)
                    {
                        var v = AddressValue(a, field);
                        if (v.Length == 0 || prefix.Length > 0 && !v.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) || list.Any(x => x.title == v)) continue;
                        list.Add(new AfItem { type = "address", id = a.Id, title = v, detail = string.Join(", ", new[] { a.Name, a.Street, a.City }.Where(x => x.Length > 0 && x != v)), icon = "fa-address-card" });
                    }
            }
            if (s.FormHistory && !IsPrivate && !kind.StartsWith("cc-") && kind != "password" && kind != "newpassword" && key.Length > 0)
                foreach (var h in App.FormHistory.Suggest(key, prefix))
                    if (!list.Any(x => x.title == h)) list.Add(new AfItem { type = "hist", title = h, value = h, del = true, icon = "fa-clock-rotate-left" });

            if (list.Count == 0) { HideAutofill(); return; }
            if (list.Any(x => x.type == "login")) list.Add(new AfItem { type = "manage", title = Loc.T("af.managePw"), icon = "fa-gear" });
            else if (list.Any(x => x.type == "card")) list.Add(new AfItem { type = "manageCards", title = Loc.T("af.manageCards"), icon = "fa-gear" });
            // the same list again (the field reported itself twice): the chosen line stays chosen
            bool same = AutofillOpen && _afTab == t && _af.Count == list.Count && _af.Zip(list, (a, b) => a.type == b.type && a.title == b.title && a.id == b.id).All(x => x);
            _af = list;
            if (!same) _afSel = -1;
            _afTab = t;
            _afKey = key;
            _afKind = kind;

            // the field's place on screen → the shell's coordinates
            try
            {
                double dpr = Math.Max(0.5, WebUi.Num(m, "dpr"));
                var v = t.View;
                var tl = v.PointToScreen(new System.Drawing.Point((int)(WebUi.Num(m, "x") * dpr), (int)(WebUi.Num(m, "y") * dpr)));
                var br = v.PointToScreen(new System.Drawing.Point((int)((WebUi.Num(m, "x") + WebUi.Num(m, "w")) * dpr), (int)((WebUi.Num(m, "y") + WebUi.Num(m, "h")) * dpr)));
                var a = ShellView.PointFromScreen(new Point(tl.X, tl.Y));
                var b = ShellView.PointFromScreen(new Point(br.X, br.Y));
                _afW = b.X - a.X;
                Suggest.Show("autofill", AfData(), new Rect(a.X, a.Y, Math.Max(10, b.X - a.X), Math.Max(4, b.Y - a.Y)), false, false);
                t.View.ExecuteScriptAsync("window.__acbAfOpen=true");
            }
            catch (Exception ex) { Program.Trace("autofill place: " + ex.Message); }
        }

        object AfData() => new
        {
            items = _af.Select((x, i) => new { x.type, x.title, x.detail, x.icon, x.del, sel = i == _afSel }).ToList(),
            anchorW = _afW,
        };

        public bool AutofillOpen => Suggest.IsOpen && Suggest.Kind == "autofill";
        public int AutofillCount => _af.Count;
        public string AutofillKind => _afKind;
        public int AutofillSelected => _afSel;

        public void HideAutofill()
        {
            _afBlur?.Stop();
            if (Suggest.Kind == "autofill") Suggest.Hide();
            try { _afTab?.View?.ExecuteScriptAsync("window.__acbAfOpen=false"); } catch (Exception) { }
            _af.Clear();
        }

        /// <summary>The field lost the cursor: the list goes a moment later (a click in the list comes first).</summary>
        /// <summary>The screenshots: the list stays while the window is captured (that takes the keyboard from the page).</summary>
        internal bool KeepAutofill;

        public void OnFieldBlur(BrowserTab t, bool scroll)
        {
            if (!AutofillOpen || KeepAutofill) return;
            if (scroll) { HideAutofill(); return; }
            if (_afBlur == null)
            {
                _afBlur = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(300) };
                _afBlur.Tick += (o, e) => HideAutofill();
            }
            _afBlur.Stop();
            _afBlur.Start();
        }

        public void OnFieldKey(BrowserTab t, string key)
        {
            if (!AutofillOpen || _af.Count == 0) return;
            switch (key)
            {
                case "ArrowDown": _afSel = (_afSel + 1) % _af.Count; break;
                case "ArrowUp": _afSel = _afSel <= 0 ? _af.Count - 1 : _afSel - 1; break;
                case "Enter":
                    if (_afSel >= 0) PickAutofill(_afSel);
                    else HideAutofill();
                    return;
                case "Delete":
                    if (_afSel >= 0 && _af[_afSel].del) { DeleteAutofill(_afSel); return; }
                    return;
                default: HideAutofill(); return;
            }
            Suggest.Update(AfData());
        }

        public void AutofillCommand(JsonElement m)
        {
            int i = WebUi.Int(m, "i", -1);
            if (WebUi.Str(m, "cmd") == "del") DeleteAutofill(i);
            else PickAutofill(i);
        }

        void DeleteAutofill(int i)
        {
            if (i < 0 || i >= _af.Count) return;
            App.FormHistory.Remove(_afKey, _af[i].value);
            App.FormHistory.Save();
            _af.RemoveAt(i);
            _afSel = Math.Min(_afSel, _af.Count - 1);
            if (_af.All(x => x.type == "manage" || x.type == "manageCards")) { HideAutofill(); return; }
            Suggest.Update(AfData());
        }

        void PickAutofill(int i)
        {
            if (i < 0 || i >= _af.Count || _afTab?.View == null) return;
            var it = _af[i];
            var t = _afTab;
            var v = t.View;
            HideAutofill();
            switch (it.type)
            {
                case "login":
                {
                    var l = App.Passwords.Data.Logins.FirstOrDefault(x => x.Id == it.id);
                    if (l == null) return;
                    v.ExecuteScriptAsync(WebEnv.FillLoginHereScript(l.User, App.Passwords.Reveal(l)));
                    App.Passwords.MarkUsed(l);
                    break;
                }
                case "genpw":
                    v.ExecuteScriptAsync(WebEnv.PasswordFillScript(_afPw));
                    try { Clipboard.SetText(_afPw); } catch (Exception) { }
                    Toast(Loc.T("pw.generated"), "fa-key");
                    break;
                case "address":
                {
                    var a = App.Settings.Addresses.FirstOrDefault(x => x.Id == it.id);
                    if (a != null) v.ExecuteScriptAsync(WebEnv.AutofillScript(a));
                    break;
                }
                case "card":
                {
                    var c = App.Cards.Data.Cards.FirstOrDefault(x => x.Id == it.id);
                    if (c == null) return;
                    v.ExecuteScriptAsync(WebEnv.CardFillScript(App.Cards.Reveal(c), c.Name, c.Month, c.Year));
                    c.Used = DateTime.UtcNow;
                    App.Cards.Persist();
                    break;
                }
                case "hist": v.ExecuteScriptAsync(WebEnv.SetFocusedScript(it.value)); break;
                case "manage": OpenSettings("passwords"); break;
                case "manageCards": OpenSettings("forms"); break;
            }
        }

        // ------------------------------------------------------------------ addresses by field

        static string? AddressField(string kind, string[] keys)
        {
            if (kind == "email") return "email";
            if (kind == "phone") return "phone";
            var h = string.Join(" ", keys).ToLowerInvariant();
            if (h.Contains("email") || h.Contains("mail")) return "email";
            if (h.Contains("tel") || h.Contains("phone")) return "phone";
            if (System.Text.RegularExpressions.Regex.IsMatch(h, "organi[sz]ation|company")) return "company";
            if (System.Text.RegularExpressions.Regex.IsMatch(h, "street|address-line1|address1|addr")) return "street";
            if (System.Text.RegularExpressions.Regex.IsMatch(h, "address-level2|city|town")) return "city";
            if (System.Text.RegularExpressions.Regex.IsMatch(h, "postal|zip")) return "zip";
            if (System.Text.RegularExpressions.Regex.IsMatch(h, "country")) return "country";
            if (System.Text.RegularExpressions.Regex.IsMatch(h, "address-level1|region|state|province")) return "region";
            if (System.Text.RegularExpressions.Regex.IsMatch(h, "(^|[^a-z])(name|fullname|full-name|fio)([^a-z]|$)") && !h.Contains("user")) return "name";
            return null;
        }

        static string AddressValue(AddressProfile a, string field) => field switch
        {
            "email" => a.Email, "phone" => a.Phone, "company" => a.Company, "street" => a.Street, "city" => a.City,
            "zip" => a.Zip, "country" => a.Country, "region" => a.Region, "name" => a.Name, _ => "",
        } ?? "";

        // ------------------------------------------------------------------ what was sent: form history, cards

        public void OnFormSent(BrowserTab t, JsonElement m)
        {
            if (IsPrivate) return;
            var s = App.Settings;
            if (s.FormHistory && m.TryGetProperty("fields", out var fs) && fs.ValueKind == JsonValueKind.Array)
            {
                foreach (var f in fs.EnumerateArray())
                {
                    var k = f.TryGetProperty("key", out var ka) && ka.ValueKind == JsonValueKind.Array ? ka.EnumerateArray().Select(x => x.GetString() ?? "").ToArray() : new string[3];
                    App.FormHistory.Add(FormHistory.KeyOf(k.ElementAtOrDefault(0) ?? "", k.ElementAtOrDefault(1) ?? "", k.ElementAtOrDefault(2) ?? ""), WebUi.Str(f, "value"));
                }
                App.FormHistory.Save();
            }
            if (s.SaveCards && m.TryGetProperty("card", out var card) && card.ValueKind == JsonValueKind.Object)
            {
                var number = CardTools.Digits(WebUi.Str(card, "cc-number"));
                var host = t.Host;
                if (!CardTools.Luhn(number) || App.Cards.Has(number) || App.Cards.Data.NeverHosts.Contains(host)) return;
                var name = WebUi.Str(card, "cc-name");
                var (mo, yr) = CardTools.ParseExpiry(WebUi.Str(card, "cc-exp"));
                if (mo == 0)
                {
                    int.TryParse(WebUi.Str(card, "cc-exp-month"), out mo);
                    int.TryParse(WebUi.Str(card, "cc-exp-year"), out yr);
                }
                var masked = (CardTools.Brand(number) + " •••• " + CardTools.Last4(number)).Trim();
                ShowInfo("card", Loc.T("card.ask", masked), "fa-credit-card", Loc.T("pw.save"), Loc.T("pw.never"), a =>
                {
                    if (a == "yes") { App.Cards.Save(number, name, mo, yr); Toast(Loc.T("card.saved"), "fa-credit-card"); }
                    else if (a == "no" && host.Length > 0) { App.Cards.Data.NeverHosts.Add(host); App.Cards.Persist(); }
                });
            }
        }
    }
}

namespace ArtCore.Browser
{
    public static class ClearTools
    {
        public static List<string> KeepHosts(string text) =>
            (text ?? "").Split(new[] { '\n', '\r', ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(h => UrlInput.HostOf(h.Contains("://") ? h : "https://" + h).TrimStart('.').ToLowerInvariant())
                .Select(h => h.StartsWith("www.") ? h.Substring(4) : h).Where(h => h.Length > 0).Distinct().ToList();

        static bool Kept(string domain, List<string> keep)
        {
            domain = (domain ?? "").TrimStart('.').ToLowerInvariant();
            return keep.Any(k => domain == k || domain.EndsWith("." + k) || k.EndsWith("." + domain));
        }

        /// <summary>All cookies go, except those of the kept sites (and their subdomains).</summary>
        public static async Task DeleteCookiesExcept(List<string> keep)
        {
            var mgr = Cef.GetGlobalCookieManager();
            if (keep.Count == 0) { await mgr.DeleteCookiesAsync("", ""); return; }
            var all = await mgr.VisitAllCookiesAsync();
            foreach (var c in all.Where(c => !Kept(c.Domain, keep)))
                await mgr.DeleteCookiesAsync((c.Secure ? "https://" : "http://") + (c.Domain ?? "").TrimStart('.') + c.Path, c.Name);
        }
    }

    public sealed partial class MainWindow
    {
        // ------------------------------------------------------------------ efficiency mode

        public static bool OnBattery
        {
            get
            {
                try { return System.Windows.Forms.SystemInformation.PowerStatus.PowerLineStatus == System.Windows.Forms.PowerLineStatus.Offline; }
                catch (Exception) { return false; }
            }
        }

        public static bool EfficiencyActive => Efficiency.Active(App.Settings.EfficiencyMode, OnBattery);
        bool _effShown;

        /// <summary>Every minute with the sleep timer: the leaf in the toolbar follows the power source.</summary>
        void CheckEfficiency()
        {
            bool on = EfficiencyActive;
            if (on != _effShown) { _effShown = on; SendState(); }
        }

        // ------------------------------------------------------------------ workspaces

        /// <summary>The workspace this window shows ("" = an ordinary window).</summary>
        public string WorkspaceId { get; set; } = "";

        public Workspace? CurrentWorkspace => App.Settings.Workspaces.FirstOrDefault(w => w.Id == WorkspaceId);

        object WorkspacesData() => new
        {
            current = WorkspaceId,
            list = App.Settings.Workspaces.OrderByDescending(x => x.Used).Select(x => new
            {
                id = x.Id, name = x.Name, color = x.Color, icon = x.Icon,
                tabs = App.Windows.FirstOrDefault(w => w.WorkspaceId == x.Id)?.Tabs.Count ?? x.Tabs.Count,
                open = App.Windows.Any(w => w.WorkspaceId == x.Id),
            }).ToList(),
        };

        /// <summary>A workspace opens in a window of its own with its tabs (like Edge); an open one comes to the front.</summary>
        public void OpenWorkspace(string id)
        {
            var ws = App.Settings.Workspaces.FirstOrDefault(x => x.Id == id);
            if (ws == null) return;
            Flyout.Hide();
            var open = App.Windows.FirstOrDefault(w => w.WorkspaceId == id);
            if (open != null) { App.BringToFront(open); return; }
            ws.Used = DateTime.UtcNow;
            var sw = new SessionWindow { Tabs = ws.Tabs.ToList(), Groups = ws.Groups.ToList() };
            var nw = sw.Tabs.Count > 0 ? App.OpenWindow(false, null, sw) : App.OpenWindow(false, new List<string>());
            nw.WorkspaceId = id;
            nw.SendState();
            App.SaveSettings();
        }

        public void NewWorkspace(string name, bool moveTabs)
        {
            var colors = new[] { "#4f5bd5", "#c239b3", "#107c10", "#ca5010", "#038387", "#d13438", "#8764b8", "#5c6b7a" };
            var ws = new Workspace
            {
                Name = string.IsNullOrWhiteSpace(name) ? Loc.T("ws.default", App.Settings.Workspaces.Count + 1) : name.Trim(),
                Color = colors[App.Settings.Workspaces.Count % colors.Length],
            };
            App.Settings.Workspaces.Add(ws);
            if (moveTabs && WorkspaceId.Length == 0)
            {
                // this window becomes the workspace
                WorkspaceId = ws.Id;
                SaveWorkspace();
                App.SaveSettings();
                SendState();
                Flyout.Hide();
                return;
            }
            App.SaveSettings();
            OpenWorkspace(ws.Id);
        }

        /// <summary>The window's tabs go into its workspace (on every change, so closing the window keeps them).</summary>
        public void SaveWorkspace()
        {
            var ws = CurrentWorkspace;
            if (ws == null || IsPrivate) return;
            var sw = Snapshot();
            ws.Tabs = sw.Tabs;
            ws.Groups = sw.Groups;
            ws.Used = DateTime.UtcNow;
        }

        public void WorkspaceCommand(JsonElement m)
        {
            var id = WebUi.Str(m, "id");
            switch (WebUi.Str(m, "cmd"))
            {
                case "open": OpenWorkspace(id); break;
                case "new": NewWorkspace(WebUi.Str(m, "name"), WebUi.Bool(m, "move")); break;
                case "rename":
                {
                    var ws = App.Settings.Workspaces.FirstOrDefault(x => x.Id == id);
                    if (ws == null) break;
                    var name = WebUi.Str(m, "name").Trim();
                    if (name.Length > 0) ws.Name = name;
                    var color = WebUi.Str(m, "color");
                    if (System.Text.RegularExpressions.Regex.IsMatch(color, "^#[0-9a-fA-F]{6}$")) ws.Color = color;
                    App.SaveSettings();
                    foreach (var w in App.Windows) w.SendState();
                    Flyout.Update(WorkspacesData());
                    break;
                }
                case "delete":
                {
                    var ws = App.Settings.Workspaces.FirstOrDefault(x => x.Id == id);
                    if (ws == null) break;
                    if (Dialogs.Confirm(this, Loc.T("ws.delete"), Loc.T("ws.deleteAsk", ws.Name), Loc.T("btn.remove"), Loc.T("btn.cancel"))?.Button != "yes") break;
                    App.Settings.Workspaces.Remove(ws);
                    foreach (var w in App.Windows.Where(x => x.WorkspaceId == id)) { w.WorkspaceId = ""; w.SendState(); }
                    App.SaveSettings();
                    Flyout.Update(WorkspacesData());
                    break;
                }
            }
        }
    }
}
