using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace ArtCore.Browser.Core
{
    /// <summary>Sync between PCs through a shared folder (Dropbox, OneDrive, a USB stick): every PC writes its own encrypted file
    /// there and merges the files of the others. No server, no account — only the passphrase, the same on every PC.</summary>
    public static class SyncCrypto
    {
        static readonly byte[] Magic = Encoding.ASCII.GetBytes("ACBSYNC1");
        public const int Iterations = 150000;

        public sealed class WrongPassphraseException : Exception
        {
            public WrongPassphraseException() : base("wrong passphrase or damaged file") { }
        }

        static readonly Dictionary<string, byte[]> KeyCache = new Dictionary<string, byte[]>();

        static byte[] Keys(string passphrase, byte[] salt)
        {
            var id = Convert.ToBase64String(salt) + "\n" + passphrase;
            lock (KeyCache)
            {
                if (KeyCache.TryGetValue(id, out var k)) return k;
                using (var kdf = new Rfc2898DeriveBytes(passphrase, salt, Iterations, HashAlgorithmName.SHA256))
                    k = kdf.GetBytes(64);           // 32 for AES-256, 32 for HMAC-SHA256
                KeyCache[id] = k;
                return k;
            }
        }

        public static byte[] Encrypt(string passphrase, byte[] plain)
        {
            var salt = new byte[16];
            var iv = new byte[16];
            using (var rng = RandomNumberGenerator.Create())
            {
                rng.GetBytes(salt);
                rng.GetBytes(iv);
            }
            var k = Keys(passphrase, salt);
            byte[] ct;
            using (var aes = Aes.Create())
            {
                aes.KeySize = 256;
                aes.Mode = CipherMode.CBC;
                aes.Padding = PaddingMode.PKCS7;
                aes.Key = k.Take(32).ToArray();
                aes.IV = iv;
                using (var enc = aes.CreateEncryptor()) ct = enc.TransformFinalBlock(plain, 0, plain.Length);
            }
            var body = Magic.Concat(salt).Concat(iv).Concat(ct).ToArray();
            using (var mac = new HMACSHA256(k.Skip(32).ToArray()))
                return body.Concat(mac.ComputeHash(body)).ToArray();
        }

        public static byte[] Decrypt(string passphrase, byte[] data)
        {
            if (data.Length < Magic.Length + 32 + 16 + 32 || !data.Take(Magic.Length).SequenceEqual(Magic)) throw new WrongPassphraseException();
            var salt = data.Skip(8).Take(16).ToArray();
            var iv = data.Skip(24).Take(16).ToArray();
            var body = data.Take(data.Length - 32).ToArray();
            var tag = data.Skip(data.Length - 32).ToArray();
            var k = Keys(passphrase, salt);
            using (var mac = new HMACSHA256(k.Skip(32).ToArray()))
            {
                var want = mac.ComputeHash(body);
                int diff = 0;
                for (int i = 0; i < 32; i++) diff |= want[i] ^ tag[i];
                if (diff != 0) throw new WrongPassphraseException();
            }
            using (var aes = Aes.Create())
            {
                aes.KeySize = 256;
                aes.Mode = CipherMode.CBC;
                aes.Padding = PaddingMode.PKCS7;
                aes.Key = k.Take(32).ToArray();
                aes.IV = iv;
                using (var dec = aes.CreateDecryptor()) return dec.TransformFinalBlock(body, 40, body.Length - 40);
            }
        }
    }

    public class SyncFavorite
    {
        public string Id { get; set; } = "";
        /// <summary>"bar", "other" or the id of the folder it is in.</summary>
        public string Parent { get; set; } = "";
        public string Title { get; set; } = "";
        public string? Url { get; set; }
        public DateTime Changed { get; set; }
    }

    public class SyncLogin
    {
        public string Origin { get; set; } = "";
        public string User { get; set; } = "";
        public string Password { get; set; } = "";
        public DateTime Saved { get; set; }
    }

    /// <summary>What one PC puts into the sync folder (encrypted as a whole).</summary>
    public class SyncSnapshot
    {
        public string Machine { get; set; } = "";
        public DateTime Written { get; set; }
        public string Version { get; set; } = AppInfo.Version;
        public List<SyncFavorite> Favorites { get; set; } = new List<SyncFavorite>();
        public Dictionary<string, DateTime> FavoritesDeleted { get; set; } = new Dictionary<string, DateTime>();
        /// <summary>null when this PC doesn't sync passwords.</summary>
        public List<SyncLogin>? Logins { get; set; }
        public Dictionary<string, DateTime> LoginsDeleted { get; set; } = new Dictionary<string, DateTime>();
        public List<string> Never { get; set; } = new List<string>();
    }

    public sealed class SyncResult
    {
        public int FavoritesAdded, FavoritesChanged, FavoritesRemoved, LoginsAdded, LoginsChanged, LoginsRemoved;
        public bool Any => FavoritesAdded + FavoritesChanged + FavoritesRemoved + LoginsAdded + LoginsChanged + LoginsRemoved > 0;
    }

    public static class SyncEngine
    {
        public const string Extension = ".acbsync";
        public const string FolderName = "ArtCore Browser Sync";

        public static string FileName(string machine) => YtDlp.SafeName(machine, "PC") + Extension;

        public static SyncSnapshot Snapshot(string machine, BookmarkStore favorites, PasswordStore? passwords)
        {
            var s = new SyncSnapshot { Machine = machine, Written = DateTime.UtcNow };
            void Walk(BookmarkNode folder, string parentId)
            {
                foreach (var c in folder.Children!)
                {
                    s.Favorites.Add(new SyncFavorite { Id = c.Id, Parent = parentId, Title = c.Title, Url = c.Url, Changed = c.Changed });
                    if (c.IsFolder) Walk(c, c.Id);
                }
            }
            Walk(favorites.Bar, "bar");
            Walk(favorites.Other, "other");
            s.FavoritesDeleted = new Dictionary<string, DateTime>(favorites.Data.Deleted);
            if (passwords != null)
            {
                s.Logins = passwords.Data.Logins.Select(l => new SyncLogin { Origin = l.Origin, User = l.User, Password = passwords.Reveal(l), Saved = l.Saved })
                                    .Where(l => l.Password.Length > 0).ToList();
                s.LoginsDeleted = new Dictionary<string, DateTime>(passwords.Data.Deleted);
                s.Never = passwords.Data.Never.ToList();
            }
            return s;
        }

        public static byte[] Write(SyncSnapshot s, string passphrase) =>
            SyncCrypto.Encrypt(passphrase, Encoding.UTF8.GetBytes(JsonSerializer.Serialize(s, JsonFile.Options)));

        public static SyncSnapshot Read(byte[] data, string passphrase) =>
            JsonSerializer.Deserialize<SyncSnapshot>(Encoding.UTF8.GetString(SyncCrypto.Decrypt(passphrase, data)), JsonFile.Options) ?? new SyncSnapshot();

        /// <summary>Takes another PC's favorites and passwords in: new ones are added, the newer change of the same one wins,
        /// what was removed there (and not changed here since) is removed here too. Duplicates (the same address in the same
        /// folder, a folder of the same name) are not created.</summary>
        public static SyncResult Merge(SyncSnapshot remote, BookmarkStore favorites, PasswordStore? passwords)
        {
            var r = new SyncResult();
            MergeFavorites(remote, favorites, r);
            if (passwords != null && remote.Logins != null) MergeLogins(remote, passwords, r);
            return r;
        }

        static void MergeFavorites(SyncSnapshot remote, BookmarkStore fav, SyncResult r)
        {
            var local = new Dictionary<string, BookmarkNode>();
            foreach (var root in new[] { fav.Bar, fav.Other })
                foreach (var n in BookmarkStore.Walk(root))
                    if (n != root) local[n.Id] = n;
            var alias = new Dictionary<string, BookmarkNode>();
            BookmarkNode? Lookup(string id)
            {
                if (id == "bar") return fav.Bar;
                if (id == "other") return fav.Other;
                if (local.TryGetValue(id, out var n)) return n;
                return alias.TryGetValue(id, out var a) ? a : null;
            }
            bool changed = false;

            foreach (var rf in remote.Favorites)
            {
                if (string.IsNullOrEmpty(rf.Id)) continue;
                if (fav.Data.Deleted.TryGetValue(rf.Id, out var gone) && gone >= rf.Changed) continue;
                var parent = Lookup(rf.Parent);
                if (local.TryGetValue(rf.Id, out var ln))
                {
                    if (rf.Changed <= ln.Changed) continue;
                    ln.Title = rf.Title;
                    if (!ln.IsFolder && rf.Url != null) ln.Url = rf.Url;
                    ln.Modified = rf.Changed;
                    var cur = fav.ParentOf(ln);
                    if (parent != null && parent.IsFolder && cur != null && cur != parent && !BookmarkStore.Walk(ln).Contains(parent))
                    {
                        cur.Children!.Remove(ln);
                        parent.Children!.Add(ln);
                    }
                    r.FavoritesChanged++;
                    changed = true;
                    continue;
                }
                if (parent == null || !parent.IsFolder) continue;
                if (rf.Url == null)
                {
                    var same = parent.Children!.FirstOrDefault(c => c.IsFolder && string.Equals(c.Title, rf.Title, StringComparison.CurrentCultureIgnoreCase));
                    if (same != null) { alias[rf.Id] = same; continue; }
                    var f = BookmarkNode.Folder(rf.Title);
                    f.Id = rf.Id;
                    f.Added = f.Modified = rf.Changed;
                    parent.Children!.Add(f);
                    local[f.Id] = f;
                }
                else
                {
                    if (parent.Children!.Any(c => !c.IsFolder && c.Url == rf.Url)) continue;
                    var l = BookmarkNode.Link(rf.Title, rf.Url);
                    l.Id = rf.Id;
                    l.Added = l.Modified = rf.Changed;
                    parent.Children!.Add(l);
                    local[l.Id] = l;
                }
                r.FavoritesAdded++;
                changed = true;
            }

            foreach (var kv in remote.FavoritesDeleted)
            {
                if (!fav.Data.Deleted.TryGetValue(kv.Key, out var mine) || mine < kv.Value) fav.Data.Deleted[kv.Key] = kv.Value;
                if (!local.TryGetValue(kv.Key, out var ln) || ln.Changed > kv.Value) continue;
                var p = fav.ParentOf(ln);
                if (p == null) continue;
                p.Children!.Remove(ln);
                foreach (var n in BookmarkStore.Walk(ln)) local.Remove(n.Id);
                r.FavoritesRemoved++;
                changed = true;
            }
            if (changed) fav.Touch();
            else fav.Save();
        }

        static void MergeLogins(SyncSnapshot remote, PasswordStore pw, SyncResult r)
        {
            var data = pw.Data;
            bool changed = false;
            foreach (var rl in remote.Logins!)
            {
                if (rl.Origin.Length == 0 || rl.Password.Length == 0) continue;
                var key = LoginData.Key(rl.Origin, rl.User);
                if (data.Deleted.TryGetValue(key, out var gone) && gone >= rl.Saved) continue;
                var l = data.Logins.FirstOrDefault(x => x.Origin == rl.Origin && x.User == rl.User);
                if (l == null)
                {
                    data.Logins.Add(new Login
                    {
                        Origin = rl.Origin, User = rl.User, Saved = rl.Saved,
                        Secret = Convert.ToBase64String(pw.Protect(Encoding.UTF8.GetBytes(rl.Password))),
                    });
                    r.LoginsAdded++;
                    changed = true;
                }
                else if (rl.Saved > l.Saved)
                {
                    if (pw.Reveal(l) != rl.Password)
                    {
                        l.Secret = Convert.ToBase64String(pw.Protect(Encoding.UTF8.GetBytes(rl.Password)));
                        r.LoginsChanged++;
                        changed = true;
                    }
                    l.Saved = rl.Saved;
                }
            }
            foreach (var kv in remote.LoginsDeleted)
            {
                if (!data.Deleted.TryGetValue(kv.Key, out var mine) || mine < kv.Value) data.Deleted[kv.Key] = kv.Value;
                int n = data.Logins.RemoveAll(l => LoginData.Key(l.Origin, l.User) == kv.Key && l.Saved <= kv.Value);
                if (n > 0) { r.LoginsRemoved += n; changed = true; }
            }
            foreach (var o in remote.Never)
                if (!data.Never.Contains(o)) { data.Never.Add(o); changed = true; }
            if (changed || remote.LoginsDeleted.Count > 0) pw.Save();
        }
    }
}
