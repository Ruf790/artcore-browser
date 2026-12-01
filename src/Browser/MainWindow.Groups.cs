using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using ArtCore.Browser.Core;

namespace ArtCore.Browser
{
    /// <summary>A named, colored group of neighbouring tabs (pinned tabs are never in one).</summary>
    public sealed class TabGroup
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N").Substring(0, 10);
        public string Title { get; set; } = "";
        public string Color { get; set; } = "blue";
        public bool Collapsed { get; set; }
    }

    public sealed partial class MainWindow
    {
        public List<TabGroup> Groups { get; } = new List<TabGroup>();

        object GroupInfo(TabGroup g) => new
        {
            id = g.Id, title = g.Title, color = GroupColors.Hex(g.Color), cname = g.Color, collapsed = g.Collapsed,
            count = Tabs.Count(x => x.Group == g),
        };

        TabGroup? GroupById(string id) => Groups.FirstOrDefault(g => g.Id == id);

        /// <summary>The tab starts a new group (where it stands).</summary>
        public TabGroup NewGroup(BrowserTab t, string title = "")
        {
            if (t.Pinned) SetPinned(t, false);
            var g = new TabGroup { Title = title, Color = GroupColors.Next(Groups.Select(x => x.Color)) };
            Groups.Add(g);
            if (t.Group != null) LeaveGroup(t, false);
            t.Group = g;
            AfterGroupChange();
            return g;
        }

        /// <summary>The tab moves to the end of the group.</summary>
        public void JoinGroup(BrowserTab t, TabGroup g)
        {
            if (t.Group == g || !Groups.Contains(g)) return;
            if (t.Pinned) SetPinned(t, false);
            Tabs.Remove(t);
            int last = Tabs.FindLastIndex(x => x.Group == g);
            Tabs.Insert(last < 0 ? Tabs.Count : last + 1, t);
            t.Group = g;
            g.Collapsed = false;
            AfterGroupChange();
        }

        /// <summary>The tab leaves its group and stands right after it.</summary>
        public void LeaveGroup(BrowserTab t, bool refresh = true)
        {
            var g = t.Group;
            if (g == null) return;
            Tabs.Remove(t);
            int last = Tabs.FindLastIndex(x => x.Group == g);
            Tabs.Insert(last < 0 ? Math.Min(Tabs.Count, Tabs.Count(x => x.Pinned)) : last + 1, t);
            t.Group = null;
            if (refresh) AfterGroupChange();
        }

        /// <summary>After a tab was dragged: between two tabs of a group it joins it, outside its group it leaves it.</summary>
        void FixGroupAfterMove(BrowserTab t)
        {
            int i = Tabs.IndexOf(t);
            var prev = i > 0 ? Tabs[i - 1].Group : null;
            var next = i < Tabs.Count - 1 ? Tabs[i + 1].Group : null;
            var before = t.Group;
            if (t.Pinned) t.Group = null;
            else if (prev != null && prev == next) t.Group = prev;
            else if (t.Group != null && prev != t.Group && next != t.Group) t.Group = null;
            if (before != t.Group) AfterGroupChange();
        }

        /// <summary>Empty groups go away; tabs are told; the session is saved.</summary>
        void AfterGroupChange()
        {
            Groups.RemoveAll(g => !Tabs.Any(x => x.Group == g));
            SendTabs();
            App.SessionChanged();
        }

        void GroupCommand(string gid, string cmd, JsonElement m)
        {
            var g = GroupById(gid);
            if (g == null) return;
            switch (cmd)
            {
                case "collapse":
                    g.Collapsed = !g.Collapsed;
                    // the active tab can't hide in a collapsed group: another tab becomes active
                    if (g.Collapsed && Active?.Group == g)
                    {
                        var other = Tabs.FirstOrDefault(x => x.Group != g && Tabs.IndexOf(x) > Tabs.FindLastIndex(y => y.Group == g))
                                    ?? Tabs.LastOrDefault(x => x.Group != g);
                        if (other != null) { Activate(other); break; }
                        g.Collapsed = false;
                    }
                    if (Flyout.Kind == "groupmenu") Flyout.Hide();
                    if (g.Collapsed && App.Settings.FreezeCollapsedGroups) FreezeGroup(g);
                    SendTabs();
                    App.SessionChanged();
                    break;
                case "freeze":
                    Flyout.Hide();
                    Toast(Loc.T("grp.frozen", FreezeGroup(g)), "fa-snowflake");
                    break;
                case "rename":
                    g.Title = WebUi.Str(m, "title").Trim();
                    SendTabs();
                    App.SessionChanged();
                    break;
                case "color":
                    var c = WebUi.Str(m, "color");
                    if (Array.IndexOf(GroupColors.Names, c) >= 0) g.Color = c;
                    SendTabs();
                    if (Flyout.Kind == "groupmenu") Flyout.Update(FlyoutData("groupmenu", m));
                    App.SessionChanged();
                    break;
                case "newTab":
                {
                    Flyout.Hide();
                    var last = Tabs.LastOrDefault(x => x.Group == g);
                    var t = AddTab(null, true, last);
                    if (t.Group != g) JoinGroup(t, g);
                    break;
                }
                case "ungroup":
                    Flyout.Hide();
                    foreach (var t in Tabs.Where(x => x.Group == g)) t.Group = null;
                    AfterGroupChange();
                    break;
                case "close":
                    Flyout.Hide();
                    foreach (var t in Tabs.Where(x => x.Group == g).ToList()) CloseTab(t);
                    break;
                case "fav":
                {
                    Flyout.Hide();
                    var folder = App.Bookmarks.AddFolder(g.Title.Length > 0 ? g.Title : Loc.T("grp.unnamed"));
                    foreach (var t in Tabs.Where(x => x.Group == g && !x.IsInternal)) App.Bookmarks.Add(t.DisplayTitle, t.DisplayUrl, folder);
                    Toast(Loc.T("grp.saved", folder.Title), "fa-star");
                    break;
                }
            }
        }

        List<SessionGroup> GroupsSnapshot() => Groups.Select(g => new SessionGroup { Id = g.Id, Title = g.Title, Color = g.Color, Collapsed = g.Collapsed }).ToList();

        /// <summary>The groups of a restored window (the tabs were added with their group ids).</summary>
        public void RestoreGroups(SessionWindow sw)
        {
            foreach (var sg in sw.Groups ?? new List<SessionGroup>())
            {
                var members = sw.Tabs.Select((st, i) => new { st, i }).Where(x => x.st.Group == sg.Id && x.i < Tabs.Count).Select(x => Tabs[x.i]).ToList();
                if (members.Count == 0) continue;
                var g = new TabGroup { Id = sg.Id, Title = sg.Title, Color = Array.IndexOf(GroupColors.Names, sg.Color) >= 0 ? sg.Color : "blue", Collapsed = sg.Collapsed };
                Groups.Add(g);
                foreach (var t in members) if (!t.Pinned) t.Group = g;
            }
            if (Active?.Group != null) Active.Group.Collapsed = false;
            AfterGroupChange();
        }
    }
}
