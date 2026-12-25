using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.Json;

namespace ArtCore.Browser.Core
{
    /// <summary>3.3: a PC's history and open tabs in the sync folder. A file of its own, compressed: it changes all the time and is
    /// long, while the favorites' file is small and is also read by the versions before 3.3 (which don't look at this one).</summary>
    public class SyncVisits
    {
        public string Machine { get; set; } = "";
        public DateTime Written { get; set; }
        /// <summary>null when this PC doesn't sync its history.</summary>
        public HistoryData? History { get; set; }
        /// <summary>null when this PC doesn't show its tabs to the others.</summary>
        public List<SessionWindow>? Windows { get; set; }
    }

    public static class VisitsFile
    {
        public const string Extension = ".acbvisits";
        /// <summary>More than any real one unpacks to; stops a file made to fill the memory.</summary>
        const int MaxBytes = 200 * 1024 * 1024;

        static readonly JsonSerializerOptions Compact = new JsonSerializerOptions(JsonFile.Options) { WriteIndented = false };

        public static string FileName(string machine) => YtDlp.SafeName(machine, "PC") + Extension;

        public static byte[] Write(SyncVisits v, string passphrase)
        {
            using (var ms = new MemoryStream())
            {
                using (var gz = new GZipStream(ms, CompressionLevel.Optimal, true))
                {
                    var json = JsonSerializer.SerializeToUtf8Bytes(v, Compact);
                    gz.Write(json, 0, json.Length);
                }
                return SyncCrypto.Encrypt(passphrase, ms.ToArray());
            }
        }

        public static SyncVisits Read(byte[] data, string passphrase)
        {
            using (var ms = new MemoryStream(SyncCrypto.Decrypt(passphrase, data)))
            using (var gz = new GZipStream(ms, CompressionMode.Decompress))
            using (var o = new MemoryStream())
            {
                var buf = new byte[81920];
                int n;
                while ((n = gz.Read(buf, 0, buf.Length)) > 0)
                {
                    o.Write(buf, 0, n);
                    if (o.Length > MaxBytes) throw new InvalidDataException("the file is too big");
                }
                var v = JsonSerializer.Deserialize<SyncVisits>(Encoding.UTF8.GetString(o.ToArray()), JsonFile.Options) ?? new SyncVisits();
                v.Windows = Tabs(v.Windows);
                return v;
            }
        }

        /// <summary>The tabs worth showing on another PC: pages of the web, without empty windows.</summary>
        public static List<SessionWindow>? Tabs(IEnumerable<SessionWindow>? windows) =>
            windows?.Where(w => w?.Tabs != null)
                    .Select(w => new SessionWindow
                    {
                        Tabs = w.Tabs.Where(t => t != null && HistoryStore.Syncable(t.Url))
                                     .Select(t => new SessionTab { Url = t.Url, Title = t.Title ?? "", Pinned = t.Pinned }).ToList(),
                    })
                    .Where(w => w.Tabs.Count > 0).ToList();
    }
}
