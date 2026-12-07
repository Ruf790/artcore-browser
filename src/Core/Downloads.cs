using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text.Json.Serialization;

namespace ArtCore.Browser.Core
{
    public enum DownloadState { InProgress, Paused, Completed, Failed, Cancelled }

    /// <summary>One download in the downloads panel. Finished ones are remembered in downloads.json.</summary>
    public class DownloadEntry : INotifyPropertyChanged
    {
        string _path = "";
        long _received, _total;
        DownloadState _state;
        string _error = "";
        double _speed;

        public string Id { get; set; } = Guid.NewGuid().ToString("N");
        public string Url { get; set; } = "";
        public DateTime Started { get; set; } = DateTime.Now;
        public string Path { get => _path; set { _path = value; Raise(); Raise(nameof(FileName)); } }
        public long Received { get => _received; set { _received = value; Raise(); Raise(nameof(Progress)); Raise(nameof(StatusText)); } }
        public long Total { get => _total; set { _total = value; Raise(); Raise(nameof(Progress)); Raise(nameof(StatusText)); } }
        public DownloadState State { get => _state; set { _state = value; Raise(); Raise(nameof(StatusText)); Raise(nameof(IsActive)); Raise(nameof(IsDone)); } }
        public string Error { get => _error; set { _error = value; Raise(); Raise(nameof(StatusText)); } }
        /// <summary>A torrent sent to ArtCore Client after it finished.</summary>
        public bool SentToClient { get; set; }
        /// <summary>3.1: fetched by the browser's own engine (parts at once); a paused one continues after a restart.</summary>
        public bool Fast { get; set; }
        public string Referer { get; set; } = "";
        /// <summary>The server gives parts (ranges): a pause keeps what was fetched.</summary>
        public bool Resumable { get; set; } = true;
        int _streams;
        [JsonIgnore] public int Streams { get => _streams; set { _streams = value; Raise(nameof(StatusText)); } }

        [JsonIgnore] public double Speed { get => _speed; set { _speed = value; Raise(); Raise(nameof(StatusText)); } }
        [JsonIgnore] public string FileName => System.IO.Path.GetFileName(Path);
        [JsonIgnore] public double Progress => Total > 0 ? Math.Min(1.0, (double)Received / Total) : 0;
        [JsonIgnore] public bool IsActive => State == DownloadState.InProgress || State == DownloadState.Paused;
        [JsonIgnore] public bool IsDone => State == DownloadState.Completed;
        [JsonIgnore] public bool Exists => State == DownloadState.Completed && File.Exists(Path);

        [JsonIgnore]
        public string StatusText
        {
            get
            {
                switch (State)
                {
                    case DownloadState.InProgress:
                        var s = Total > 0
                            ? Loc.T("dl.of", Format.Size(Received), Format.Size(Total))
                            : Format.Size(Received);
                        if (Speed > 0)
                        {
                            s += " · " + Format.Speed(Speed);
                            if (Total > Received) s += " · " + Format.Eta(TimeSpan.FromSeconds((Total - Received) / Speed));
                        }
                        if (Streams > 1) s += " · " + Loc.T("dl.streams", Streams);
                        return s;
                    case DownloadState.Paused: return Loc.T("dl.paused") + " · " + Format.Size(Received);
                    case DownloadState.Completed: return SentToClient ? Loc.T("dl.sentToClient") : Format.Size(Total > 0 ? Total : Received);
                    case DownloadState.Failed: return Error.Length > 0 ? Loc.T("dl.failedWhy", Error) : Loc.T("dl.failed");
                    default: return Loc.T("dl.cancelled");
                }
            }
        }

        public event PropertyChangedEventHandler? PropertyChanged;
        void Raise([CallerMemberName] string? n = null) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(n));
        public void RefreshTexts() => Raise(nameof(StatusText));
    }

    public class DownloadData
    {
        public List<DownloadEntry> Items { get; set; } = new List<DownloadEntry>();
    }

    public static class DownloadFiles
    {
        /// <summary>"name.ext", then "name (1).ext", "name (2).ext"… — never overwrites a file already in the folder.</summary>
        public static string UniquePath(string folder, string fileName, Func<string, bool>? exists = null)
        {
            exists = exists ?? (p => File.Exists(p) || File.Exists(p + ".crdownload"));
            var name = SafeName(fileName);
            var path = System.IO.Path.Combine(folder, name);
            if (!exists(path)) return path;
            var stem = System.IO.Path.GetFileNameWithoutExtension(name);
            var ext = System.IO.Path.GetExtension(name);
            if (stem.EndsWith(".tar", StringComparison.OrdinalIgnoreCase))
            {
                ext = stem.Substring(stem.Length - 4) + ext;
                stem = stem.Substring(0, stem.Length - 4);
            }
            for (int i = 1; i < 10000; i++)
            {
                path = System.IO.Path.Combine(folder, stem + " (" + i + ")" + ext);
                if (!exists(path)) return path;
            }
            return System.IO.Path.Combine(folder, stem + " " + Guid.NewGuid().ToString("N").Substring(0, 6) + ext);
        }

        /// <summary>A file name Windows accepts (no \ / : * ? " &lt; &gt; |, no reserved names, not too long).</summary>
        public static string SafeName(string name)
        {
            name = (name ?? "").Trim().Trim('.');
            var bad = new[] { '\\', '/', ':', '*', '?', '"', '<', '>', '|' };
            var chars = name.ToCharArray();
            for (int i = 0; i < chars.Length; i++)
                if (chars[i] < 32 || Array.IndexOf(bad, chars[i]) >= 0) chars[i] = '_';
            name = new string(chars).Trim();
            if (name.Length == 0) name = "download";
            var stem = System.IO.Path.GetFileNameWithoutExtension(name).ToUpperInvariant();
            switch (stem)
            {
                case "CON": case "PRN": case "AUX": case "NUL": case "COM1": case "COM2": case "COM3": case "LPT1": case "LPT2":
                    name = "_" + name;
                    break;
            }
            if (name.Length > 180)
            {
                var ext = System.IO.Path.GetExtension(name);
                if (ext.Length > 20) ext = "";
                name = name.Substring(0, 180 - ext.Length) + ext;
            }
            return name;
        }

        public static bool IsTorrent(string fileNameOrUrl, string mime = "")
        {
            if (string.Equals(mime, "application/x-bittorrent", StringComparison.OrdinalIgnoreCase)) return true;
            var s = (fileNameOrUrl ?? "");
            int q = s.IndexOfAny(new[] { '?', '#' });
            if (q >= 0 && s.IndexOf("://", StringComparison.Ordinal) >= 0) s = s.Substring(0, q);
            return s.EndsWith(".torrent", StringComparison.OrdinalIgnoreCase);
        }

        public static bool IsMagnet(string url) =>
            (url ?? "").StartsWith("magnet:", StringComparison.OrdinalIgnoreCase);
    }

    public static class Format
    {
        static string N(double v, int dec) => v.ToString(dec == 0 ? "0" : "0.#", Loc.Culture);

        public static string Size(long bytes)
        {
            if (bytes < 1024) return bytes + " " + Loc.T("unit.b");
            double v = bytes / 1024.0;
            if (v < 1024) return N(v, 0) + " " + Loc.T("unit.kb");
            v /= 1024;
            if (v < 1024) return N(v, 1) + " " + Loc.T("unit.mb");
            v /= 1024;
            return N(v, 2 - (v >= 100 ? 1 : 0)) + " " + Loc.T("unit.gb");
        }

        public static string Speed(double bytesPerSec) => Size((long)bytesPerSec) + Loc.T("unit.perSec");

        public static string Eta(TimeSpan t)
        {
            if (t.TotalSeconds < 60) return Loc.T("eta.sec", Math.Max(1, (int)t.TotalSeconds));
            if (t.TotalMinutes < 60) return Loc.T("eta.min", (int)t.TotalMinutes);
            return Loc.T("eta.hour", (int)t.TotalHours, t.Minutes);
        }

        /// <summary>History groups: Today, Yesterday, the weekday this week, then the date.</summary>
        public static string Day(DateTime localDay, DateTime today)
        {
            var d = (today.Date - localDay.Date).TotalDays;
            if (d < 1) return Loc.T("day.today");
            if (d < 2) return Loc.T("day.yesterday");
            if (d < 7) return Loc.Culture.TextInfo.ToTitleCase(localDay.ToString("dddd", Loc.Culture));
            return localDay.ToString(Loc.Lang == "ru" ? "d MMMM yyyy" : "MMMM d, yyyy", Loc.Culture);
        }

        public static string Time(DateTime local) => local.ToString("HH:mm", CultureInfo.InvariantCulture);
    }
}
