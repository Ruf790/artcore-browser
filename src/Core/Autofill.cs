using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace ArtCore.Browser.Core
{
    // ------------------------------------------------------------------ what was typed into forms

    public class FormEntry
    {
        public string Key { get; set; } = "";
        public string Value { get; set; } = "";
        public int Count { get; set; }
        public DateTime Used { get; set; } = DateTime.UtcNow;
    }

    public class FormHistoryData
    {
        public List<FormEntry> Entries { get; set; } = new List<FormEntry>();
    }

    /// <summary>What was typed into the fields of sites (by the field's name), offered again under the field — like Edge and Chrome.</summary>
    public sealed class FormHistory
    {
        readonly string? _path;
        public FormHistoryData Data { get; private set; }
        const int Max = 5000;

        public FormHistory(string? path)
        {
            _path = path;
            Data = path != null ? JsonFile.Load<FormHistoryData>(path) : new FormHistoryData();
            if (Data.Entries == null) Data.Entries = new List<FormEntry>();
        }

        /// <summary>The field's key: its autocomplete, name or id in small letters ("email", "q", "login").</summary>
        public static string KeyOf(string autocomplete, string name, string id)
        {
            foreach (var s in new[] { autocomplete, name, id })
            {
                var k = Regex.Replace((s ?? "").Trim().ToLowerInvariant(), "\\[\\d*\\]|\\d{3,}", "");
                if (k.Length > 0 && k != "on" && k != "off") return k.Length > 60 ? k.Substring(0, 60) : k;
            }
            return "";
        }

        /// <summary>Text that isn't kept: empty, very long, a number that looks like a card, something password-like.</summary>
        public static bool Worth(string key, string value)
        {
            value = (value ?? "").Trim();
            if (key.Length == 0 || value.Length < 2 || value.Length > 200) return false;
            if (Regex.IsMatch(key, "pass|pwd|cvc|cvv|csc|card|cc-|otp|code|token|secret|pin|пароль|ssn|iban|account")) return false;
            var digits = Regex.Replace(value, "[\\s-]", "");
            if (digits.Length >= 12 && digits.All(char.IsDigit) && CardTools.Luhn(digits)) return false;
            return true;
        }

        public void Add(string key, string value)
        {
            value = (value ?? "").Trim();
            if (!Worth(key, value)) return;
            var e = Data.Entries.FirstOrDefault(x => x.Key == key && x.Value == value);
            if (e == null) Data.Entries.Add(e = new FormEntry { Key = key, Value = value });
            e.Count++;
            e.Used = DateTime.UtcNow;
            if (Data.Entries.Count > Max)
                Data.Entries = Data.Entries.OrderByDescending(x => x.Used).Take(Max * 4 / 5).ToList();
        }

        public List<string> Suggest(string key, string prefix, int max = 6)
        {
            prefix = (prefix ?? "").Trim();
            return Data.Entries.Where(x => x.Key == key && x.Value.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) && x.Value != prefix)
                       .OrderByDescending(x => x.Count).ThenByDescending(x => x.Used).Take(max).Select(x => x.Value).ToList();
        }

        public void Remove(string key, string value) => Data.Entries.RemoveAll(x => x.Key == key && x.Value == value);
        public void Clear() => Data.Entries.Clear();
        public void Save() { if (_path != null) JsonFile.Save(_path, Data); }
    }

    // ------------------------------------------------------------------ payment cards

    public class SavedCard
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N");
        public string Name { get; set; } = "";
        /// <summary>The number, encrypted for this Windows user (DPAPI), base64.</summary>
        public string Secret { get; set; } = "";
        public string Last4 { get; set; } = "";
        public string Brand { get; set; } = "";
        public int Month { get; set; }
        public int Year { get; set; }
        public string Nickname { get; set; } = "";
        public DateTime Used { get; set; }
    }

    public class CardData
    {
        public List<SavedCard> Cards { get; set; } = new List<SavedCard>();
        public List<string> NeverHosts { get; set; } = new List<string>();
    }

    /// <summary>Saved cards: only the encrypted number is on disk; the security code (CVC) is never kept.</summary>
    public sealed class CardStore
    {
        readonly string? _path;
        readonly Func<byte[], byte[]> _protect, _unprotect;
        public CardData Data { get; private set; }

        public CardStore(string? path, Func<byte[], byte[]> protect, Func<byte[], byte[]> unprotect)
        {
            _path = path;
            _protect = protect;
            _unprotect = unprotect;
            Data = path != null ? JsonFile.Load<CardData>(path) : new CardData();
            if (Data.Cards == null) Data.Cards = new List<SavedCard>();
            if (Data.NeverHosts == null) Data.NeverHosts = new List<string>();
        }

        public string Reveal(SavedCard c)
        {
            try { return Encoding.UTF8.GetString(_unprotect(Convert.FromBase64String(c.Secret))); }
            catch (Exception) { return ""; }
        }

        public bool Has(string number)
        {
            var d = CardTools.Digits(number);
            return Data.Cards.Any(c => c.Last4 == CardTools.Last4(d) && Reveal(c) == d);
        }

        public SavedCard Save(string number, string name, int month, int year, string id = "", string nickname = "")
        {
            var d = CardTools.Digits(number);
            var c = (id.Length > 0 ? Data.Cards.FirstOrDefault(x => x.Id == id) : null)
                    ?? Data.Cards.FirstOrDefault(x => x.Last4 == CardTools.Last4(d) && Reveal(x) == d);
            if (c == null) Data.Cards.Add(c = new SavedCard());
            if (d.Length > 0)
            {
                c.Secret = Convert.ToBase64String(_protect(Encoding.UTF8.GetBytes(d)));
                c.Last4 = CardTools.Last4(d);
                c.Brand = CardTools.Brand(d);
            }
            c.Name = (name ?? "").Trim();
            c.Month = month;
            c.Year = year < 100 && year > 0 ? 2000 + year : year;
            c.Nickname = (nickname ?? "").Trim();
            Persist();
            return c;
        }

        public void Remove(string id) { Data.Cards.RemoveAll(c => c.Id == id); Persist(); }
        public void Persist() { if (_path != null) JsonFile.Save(_path, Data); }
    }

    public static class CardTools
    {
        public static string Digits(string s) => new string((s ?? "").Where(char.IsDigit).ToArray());
        public static string Last4(string digits) => digits.Length >= 4 ? digits.Substring(digits.Length - 4) : digits;

        public static bool Luhn(string digits)
        {
            if (digits.Length < 12 || digits.Length > 19) return false;
            int sum = 0;
            bool dbl = false;
            for (int i = digits.Length - 1; i >= 0; i--)
            {
                int d = digits[i] - '0';
                if (d < 0 || d > 9) return false;
                if (dbl) { d *= 2; if (d > 9) d -= 9; }
                sum += d;
                dbl = !dbl;
            }
            return sum % 10 == 0;
        }

        public static string Brand(string d)
        {
            if (d.StartsWith("4")) return "Visa";
            if (Regex.IsMatch(d, "^(5[1-5]|2(2[2-9]|[3-6]\\d|7[01]|720))")) return "Mastercard";
            if (Regex.IsMatch(d, "^220[0-4]")) return "Мир";
            if (Regex.IsMatch(d, "^3[47]")) return "American Express";
            if (Regex.IsMatch(d, "^(6011|65|64[4-9])")) return "Discover";
            if (Regex.IsMatch(d, "^35(2[89]|[3-8])")) return "JCB";
            if (Regex.IsMatch(d, "^62")) return "UnionPay";
            if (Regex.IsMatch(d, "^(50|5[6-9]|6)")) return "Maestro";
            return "";
        }

        public static string Masked(SavedCard c) => (c.Brand.Length > 0 ? c.Brand + " " : "") + "•••• " + c.Last4;
        public static string Expiry(SavedCard c) => c.Month > 0 && c.Year > 0 ? c.Month.ToString("00") + "/" + (c.Year % 100).ToString("00") : "";

        /// <summary>"12/27", "12 / 2027", "1227" → month, year.</summary>
        public static (int month, int year) ParseExpiry(string s)
        {
            var m = Regex.Match(s ?? "", "^\\s*(\\d{1,2})\\s*[/\\-. ]?\\s*(\\d{2}|\\d{4})\\s*$");
            if (!m.Success) return (0, 0);
            int mo = int.Parse(m.Groups[1].Value), y = int.Parse(m.Groups[2].Value);
            if (mo < 1 || mo > 12) return (0, 0);
            return (mo, y < 100 ? 2000 + y : y);
        }
    }

    // ------------------------------------------------------------------ leaked passwords (Have I Been Pwned)

    public static class PwnedPasswords
    {
        /// <summary>SHA-1 of the password in capitals; only the first 5 letters go to the service (k-anonymity).</summary>
        public static (string prefix, string suffix) Split(string password)
        {
            using (var sha = SHA1.Create())
            {
                var h = string.Concat(sha.ComputeHash(Encoding.UTF8.GetBytes(password ?? "")).Select(b => b.ToString("X2")));
                return (h.Substring(0, 5), h.Substring(5));
            }
        }

        /// <summary>How often the password appears in the answer for its prefix ("SUFFIX:COUNT" lines), 0 = not found.</summary>
        public static int Count(string answer, string suffix)
        {
            foreach (var line in (answer ?? "").Split('\n'))
            {
                var p = line.Trim().Split(':');
                if (p.Length == 2 && string.Equals(p[0], suffix, StringComparison.OrdinalIgnoreCase) && int.TryParse(p[1], out var n)) return n;
            }
            return 0;
        }

        public const string RangeUrl = "https://api.pwnedpasswords.com/range/";
    }

    // ------------------------------------------------------------------ Chrome / Edge saved passwords and cards

    /// <summary>Chromium encrypts saved passwords and card numbers with AES-256-GCM: "v10"/"v11" + 12-byte nonce + text + 16-byte tag,
    /// the key in "Local State" (os_crypt.encrypted_key, "DPAPI" + DPAPI-encrypted). "v20" (Chrome 127+) is bound to Chrome itself
    /// and can't be read by another program.</summary>
    public static class ChromiumCrypto
    {
        /// <summary>The DPAPI-encrypted key from Local State (without its "DPAPI" prefix), null if there is none.</summary>
        public static byte[]? EncryptedKey(string localStateJson)
        {
            try
            {
                using (var doc = JsonDocument.Parse(localStateJson))
                {
                    if (!doc.RootElement.TryGetProperty("os_crypt", out var oc) || !oc.TryGetProperty("encrypted_key", out var k)) return null;
                    var raw = Convert.FromBase64String(k.GetString() ?? "");
                    if (raw.Length < 6 || Encoding.ASCII.GetString(raw, 0, 5) != "DPAPI") return null;
                    return raw.Skip(5).ToArray();
                }
            }
            catch (Exception) { return null; }
        }

        public static string Version(byte[] blob) => blob != null && blob.Length >= 3 ? Encoding.ASCII.GetString(blob, 0, 3) : "";

        /// <summary>Decrypts a "v10"/"v11" value (AES-GCM, counter mode; the tag is checked).</summary>
        public static string? Decrypt(byte[] blob, byte[] key)
        {
            var v = Version(blob);
            if ((v != "v10" && v != "v11") || blob.Length < 3 + 12 + 16 || key.Length != 32) return null;
            var nonce = blob.Skip(3).Take(12).ToArray();
            var cipher = blob.Skip(15).Take(blob.Length - 15 - 16).ToArray();
            var tag = blob.Skip(blob.Length - 16).ToArray();
            var plain = GcmCipher.Decrypt(key, nonce, cipher, tag);
            return plain == null ? null : Encoding.UTF8.GetString(plain);
        }
    }

    /// <summary>AES-GCM decryption on top of AES-ECB (works on .NET Framework, which has no AesGcm).</summary>
    public static class GcmCipher
    {
        public static byte[]? Decrypt(byte[] key, byte[] nonce, byte[] cipher, byte[] tag, byte[]? aad = null)
        {
            using (var aes = Aes.Create())
            {
                aes.Mode = CipherMode.ECB;
                aes.Padding = PaddingMode.None;
                aes.Key = key;
                using (var enc = aes.CreateEncryptor())
                {
                    byte[] Block(byte[] b) { var o = new byte[16]; enc.TransformBlock(b, 0, 16, o, 0); return o; }
                    var h = Block(new byte[16]);
                    var j0 = new byte[16];
                    Buffer.BlockCopy(nonce, 0, j0, 0, 12);
                    j0[15] = 1;
                    // the tag: GHASH over the additional data and the cipher text
                    var s = GHash(h, aad ?? new byte[0], cipher);
                    var ek = Block(j0);
                    for (int i = 0; i < 16; i++) s[i] ^= ek[i];
                    int diff = 0;
                    for (int i = 0; i < 16; i++) diff |= s[i] ^ tag[i];
                    if (diff != 0) return null;
                    // counter mode from J0 + 1
                    var plain = new byte[cipher.Length];
                    var ctr = (byte[])j0.Clone();
                    for (int off = 0; off < cipher.Length; off += 16)
                    {
                        for (int i = 15; i >= 12; i--) { if (++ctr[i] != 0) break; }
                        var ks = Block(ctr);
                        for (int i = 0; i < 16 && off + i < cipher.Length; i++) plain[off + i] = (byte)(cipher[off + i] ^ ks[i]);
                    }
                    return plain;
                }
            }
        }

        static byte[] GHash(byte[] h, byte[] aad, byte[] c)
        {
            var y = new byte[16];
            void Absorb(byte[] data)
            {
                for (int off = 0; off < data.Length; off += 16)
                {
                    for (int i = 0; i < 16 && off + i < data.Length; i++) y[i] ^= data[off + i];
                    y = Mul(y, h);
                }
            }
            Absorb(aad);
            Absorb(c);
            var len = new byte[16];
            ulong la = (ulong)aad.Length * 8, lc = (ulong)c.Length * 8;
            for (int i = 0; i < 8; i++) { len[7 - i] = (byte)(la >> (8 * i)); len[15 - i] = (byte)(lc >> (8 * i)); }
            for (int i = 0; i < 16; i++) y[i] ^= len[i];
            return Mul(y, h);
        }

        static byte[] Mul(byte[] x, byte[] y)
        {
            var z = new byte[16];
            var v = (byte[])y.Clone();
            for (int i = 0; i < 128; i++)
            {
                if ((x[i / 8] & (0x80 >> (i % 8))) != 0) for (int k = 0; k < 16; k++) z[k] ^= v[k];
                bool lsb = (v[15] & 1) != 0;
                for (int k = 15; k > 0; k--) v[k] = (byte)((v[k] >> 1) | (v[k - 1] << 7));
                v[0] >>= 1;
                if (lsb) v[0] ^= 0xe1;
            }
            return z;
        }
    }

    // ------------------------------------------------------------------ workspaces

    public class Workspace
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N").Substring(0, 10);
        public string Name { get; set; } = "";
        public string Color { get; set; } = "#4f5bd5";
        public string Icon { get; set; } = "fa-briefcase";
        public List<SessionTab> Tabs { get; set; } = new List<SessionTab>();
        public List<SessionGroup> Groups { get; set; } = new List<SessionGroup>();
        public DateTime Used { get; set; } = DateTime.UtcNow;
    }

    // ------------------------------------------------------------------ efficiency mode

    public static class Efficiency
    {
        /// <summary>Whether efficiency mode is working now: "always", "battery" (on battery power), "" off.</summary>
        public static bool Active(string mode, bool onBattery) => mode == "always" || (mode == "battery" && onBattery);

        /// <summary>Background tabs fall asleep sooner in efficiency mode (at most 5 minutes).</summary>
        public static int SleepMinutes(int normal, bool active) => active ? Math.Max(1, Math.Min(normal <= 0 ? 5 : normal, 5)) : normal;
    }
}
