using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace ArtCore.Browser.Core
{
    public class Login
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N");
        /// <summary>scheme://host[:port] of the sign-in page.</summary>
        public string Origin { get; set; } = "";
        public string User { get; set; } = "";
        /// <summary>The password, encrypted for this Windows user (DPAPI), base64.</summary>
        public string Secret { get; set; } = "";
        public DateTime Saved { get; set; } = DateTime.UtcNow;
        public DateTime Used { get; set; }
    }

    public class LoginData
    {
        public List<Login> Logins { get; set; } = new List<Login>();
        public List<string> Never { get; set; } = new List<string>();
    }

    /// <summary>Saved passwords. Only the encrypted form is on disk; Protect / Unprotect are DPAPI on Windows
    /// (tests give their own), so another Windows user or another PC cannot read them.</summary>
    public class PasswordStore
    {
        readonly string? _path;
        readonly Func<byte[], byte[]> _protect, _unprotect;
        public LoginData Data { get; private set; }
        public event Action? Changed;

        public PasswordStore(string? path, Func<byte[], byte[]> protect, Func<byte[], byte[]> unprotect)
        {
            _path = path;
            _protect = protect;
            _unprotect = unprotect;
            Data = path != null ? JsonFile.Load<LoginData>(path) : new LoginData();
        }

        public static string OriginOf(string url)
        {
            if (!Uri.TryCreate(url ?? "", UriKind.Absolute, out var u) || (u.Scheme != "https" && u.Scheme != "http")) return "";
            return u.GetLeftPart(UriPartial.Authority).ToLowerInvariant();
        }

        void Save()
        {
            if (_path != null) JsonFile.Save(_path, Data);
            Changed?.Invoke();
        }

        public List<Login> For(string url)
        {
            var o = OriginOf(url);
            return o.Length == 0 ? new List<Login>() : Data.Logins.Where(l => l.Origin == o).OrderByDescending(l => l.Used).ToList();
        }

        public bool IsNever(string url) => Data.Never.Contains(OriginOf(url));

        public void SetNever(string url)
        {
            var o = OriginOf(url);
            if (o.Length > 0 && !Data.Never.Contains(o)) { Data.Never.Add(o); Save(); }
        }

        public void RemoveNever(string origin)
        {
            if (Data.Never.Remove(origin)) Save();
        }

        /// <summary>Is this login new or changed (worth asking "save the password?")?</summary>
        public bool NeedsSaving(string url, string user, string password)
        {
            var o = OriginOf(url);
            if (o.Length == 0 || password.Length == 0 || Data.Never.Contains(o)) return false;
            var same = Data.Logins.FirstOrDefault(l => l.Origin == o && l.User == user);
            return same == null || Reveal(same) != password;
        }

        public Login Save(string url, string user, string password)
        {
            var o = OriginOf(url);
            var l = Data.Logins.FirstOrDefault(x => x.Origin == o && x.User == user);
            if (l == null) { l = new Login { Origin = o, User = user }; Data.Logins.Add(l); }
            l.Secret = Convert.ToBase64String(_protect(Encoding.UTF8.GetBytes(password)));
            l.Saved = DateTime.UtcNow;
            Save();
            return l;
        }

        public string Reveal(Login l)
        {
            try { return Encoding.UTF8.GetString(_unprotect(Convert.FromBase64String(l.Secret))); }
            catch (Exception) { return ""; }
        }

        public void MarkUsed(Login l)
        {
            l.Used = DateTime.UtcNow;
            Save();
        }

        public void Remove(string id)
        {
            if (Data.Logins.RemoveAll(l => l.Id == id) > 0) Save();
        }

        public void Clear()
        {
            Data.Logins.Clear();
            Save();
        }
    }
}
