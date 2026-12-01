using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using ArtCore.Browser.Core;
using Microsoft.Data.Sqlite;

namespace ArtCore.Browser
{
    /// <summary>Favorites and history from other browsers' profiles (their SQLite databases are copied first: the browser may be
    /// running and holding them), passwords from an exported CSV file.</summary>
    public static class Importer
    {
        public static List<BrowserProfile> Profiles() =>
            ImportSources.Find(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                               Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData));

        /// <summary>A copy of a database (with its -wal journal) to read without disturbing the browser that owns it.</summary>
        static string Copy(string db)
        {
            var dir = Path.Combine(Path.GetTempPath(), "ArtCoreBrowser", "import-" + Guid.NewGuid().ToString("N").Substring(0, 8));
            Directory.CreateDirectory(dir);
            var to = Path.Combine(dir, Path.GetFileName(db));
            CopyShared(db, to);
            foreach (var ext in new[] { "-wal", "-journal" })
                if (File.Exists(db + ext)) { try { CopyShared(db + ext, to + ext); } catch (Exception) { } }
            return to;
        }

        static void CopyShared(string from, string to)
        {
            using (var src = new FileStream(from, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (var dst = File.Create(to)) src.CopyTo(dst);
        }

        static void Drop(string copy)
        {
            SqliteConnection.ClearAllPools();
            try { Directory.Delete(Path.GetDirectoryName(copy)!, true); } catch (Exception) { }
        }

        static SqliteConnection Open(string file)
        {
            var c = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = file, Mode = SqliteOpenMode.ReadWrite, Pooling = false }.ToString());
            c.Open();
            return c;
        }

        /// <summary>The key Chromium encrypts passwords and cards with (in Local State, protected for this Windows user).</summary>
        static byte[] ChromiumKey(BrowserProfile p)
        {
            var enc = ChromiumCrypto.EncryptedKey(File.ReadAllText(p.LocalStateFile)) ?? throw new InvalidDataException(Loc.T("imp.noKey"));
            return System.Security.Cryptography.ProtectedData.Unprotect(enc, null, System.Security.Cryptography.DataProtectionScope.CurrentUser);
        }

        /// <summary>Saved passwords of Chrome / Edge / Opera / … (imported, locked = "v20", Chrome's own encryption since 127).</summary>
        public static (int imported, int locked) ChromiumPasswords(BrowserProfile p)
        {
            var key = ChromiumKey(p);
            var copy = Copy(p.LoginsFile);
            int n = 0, locked = 0;
            try
            {
                using (var c = Open(copy))
                using (var cmd = c.CreateCommand())
                {
                    cmd.CommandText = "SELECT origin_url, username_value, password_value FROM logins WHERE blacklisted_by_user = 0";
                    using (var r = cmd.ExecuteReader())
                        while (r.Read())
                        {
                            var url = r.IsDBNull(0) ? "" : r.GetString(0);
                            var user = r.IsDBNull(1) ? "" : r.GetString(1);
                            var blob = r.IsDBNull(2) ? new byte[0] : (byte[])r.GetValue(2);
                            if (blob.Length == 0 || PasswordStore.OriginOf(url).Length == 0) continue;
                            var pass = ChromiumCrypto.Decrypt(blob, key);
                            if (pass == null) { if (ChromiumCrypto.Version(blob) == "v20") locked++; continue; }
                            if (pass.Length == 0) continue;
                            if (App.Passwords.NeedsSaving(url, user, pass)) { App.Passwords.Save(url, user, pass); n++; }
                        }
                }
            }
            finally { Drop(copy); }
            App.Passwords.Save();
            return (n, locked);
        }

        public static (int imported, int locked) ChromiumCards(BrowserProfile p)
        {
            var key = ChromiumKey(p);
            var copy = Copy(p.WebDataFile);
            int n = 0, locked = 0;
            try
            {
                using (var c = Open(copy))
                using (var cmd = c.CreateCommand())
                {
                    cmd.CommandText = "SELECT name_on_card, expiration_month, expiration_year, card_number_encrypted, nickname FROM credit_cards";
                    using (var r = cmd.ExecuteReader())
                        while (r.Read())
                        {
                            var blob = r.IsDBNull(3) ? new byte[0] : (byte[])r.GetValue(3);
                            if (blob.Length == 0) continue;
                            var number = ChromiumCrypto.Decrypt(blob, key);
                            if (number == null) { if (ChromiumCrypto.Version(blob) == "v20") locked++; continue; }
                            number = CardTools.Digits(number);
                            if (!CardTools.Luhn(number) || App.Cards.Has(number)) continue;
                            App.Cards.Save(number, r.IsDBNull(0) ? "" : r.GetString(0), r.IsDBNull(1) ? 0 : Convert.ToInt32(r.GetValue(1)),
                                           r.IsDBNull(2) ? 0 : Convert.ToInt32(r.GetValue(2)), "", r.FieldCount > 4 && !r.IsDBNull(4) ? r.GetString(4) : "");
                            n++;
                        }
                }
            }
            finally { Drop(copy); }
            return (n, locked);
        }

        public static int Favorites(BrowserProfile p)
        {
            var title = Loc.T("set.importedFrom", p.Title);
            if (!p.Firefox) return App.Bookmarks.ImportChromium(File.ReadAllText(p.BookmarksFile, Encoding.UTF8), title);
            return App.Bookmarks.AddImported(FirefoxFavorites(p.BookmarksFile, title));
        }

        public static BookmarkNode FirefoxFavorites(string places, string title)
        {
            var copy = Copy(places);
            try
            {
                var rows = new List<FirefoxBookmark>();
                using (var c = Open(copy))
                using (var cmd = c.CreateCommand())
                {
                    cmd.CommandText = "SELECT b.id, b.parent, b.type, IFNULL(b.title,''), IFNULL(p.url,''), b.position, IFNULL(b.guid,'') " +
                                      "FROM moz_bookmarks b LEFT JOIN moz_places p ON b.fk = p.id";
                    using (var r = cmd.ExecuteReader())
                        while (r.Read())
                            rows.Add(new FirefoxBookmark
                            {
                                Id = r.GetInt64(0), Parent = r.IsDBNull(1) ? 0 : r.GetInt64(1), Type = r.GetInt32(2), Title = r.GetString(3),
                                Url = r.GetString(4), Position = r.IsDBNull(5) ? 0 : r.GetInt64(5), Guid = r.GetString(6),
                            });
                }
                return FirefoxBookmarks.Tree(rows, title, out _);
            }
            finally { Drop(copy); }
        }

        /// <summary>The last 90 days of history (newest 20 000 addresses).</summary>
        public static int History(BrowserProfile p)
        {
            var copy = Copy(p.HistoryFile);
            try
            {
                var items = new List<(string, string, DateTime, int)>();
                using (var c = Open(copy))
                using (var cmd = c.CreateCommand())
                {
                    cmd.CommandText = p.Firefox
                        ? "SELECT url, IFNULL(title,''), last_visit_date, visit_count FROM moz_places WHERE last_visit_date IS NOT NULL AND hidden = 0 " +
                          "ORDER BY last_visit_date DESC LIMIT 20000"
                        : "SELECT url, IFNULL(title,''), last_visit_time, visit_count FROM urls WHERE hidden = 0 ORDER BY last_visit_time DESC LIMIT 20000";
                    using (var r = cmd.ExecuteReader())
                        while (r.Read())
                        {
                            long t = r.IsDBNull(2) ? 0 : r.GetInt64(2);
                            items.Add((r.GetString(0), r.GetString(1), p.Firefox ? ImportSources.FirefoxTime(t) : ImportSources.ChromiumTime(t), r.IsDBNull(3) ? 1 : r.GetInt32(3)));
                        }
                }
                int n = App.History.Import(items);
                App.History.Save();
                return n;
            }
            finally { Drop(copy); }
        }

        /// <summary>Passwords from a CSV export; the ones already saved the same stay as they are.</summary>
        public static int Passwords(string csvFile)
        {
            int n = 0;
            foreach (var (url, user, pass) in PasswordCsv.Parse(File.ReadAllText(csvFile, Encoding.UTF8)))
            {
                if (!App.Passwords.NeedsSaving(url, user, pass) && App.Passwords.For(url).Any(l => l.User == user)) continue;
                App.Passwords.Save(url, user, pass);
                n++;
            }
            return n;
        }
    }
}
