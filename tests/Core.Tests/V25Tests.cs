using System;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using ArtCore.Browser.Core;

namespace ArtCore.Browser.Tests
{
    static partial class Program
    {
        static byte[] Hex(string h) => Enumerable.Range(0, h.Length / 2).Select(i => Convert.ToByte(h.Substring(i * 2, 2), 16)).ToArray();

        [Test]
        static void AutofillStores()
        {
            // form history
            var fh = new FormHistory(null);
            A.Eq("email", FormHistory.KeyOf("Email", "user_mail", ""));
            A.Eq("q", FormHistory.KeyOf("", "q", "search"));
            A.Eq("items", FormHistory.KeyOf("off", "items[12]", ""));
            fh.Add("email", "ivan@example.com"); fh.Add("email", "ivan@example.com"); fh.Add("email", "irina@example.org");
            fh.Add("password", "secret123");                      // never kept
            fh.Add("number", "4111 1111 1111 1111");              // a card number: never kept
            fh.Add("q", "x");                                     // too short
            A.Eq(2, fh.Data.Entries.Count);
            var sug = fh.Suggest("email", "i");
            A.Eq("ivan@example.com", sug[0], "the one typed more often first");
            A.Eq(1, fh.Suggest("email", "ir").Count);
            A.Eq(0, fh.Suggest("email", "ivan@example.com").Count, "not what is already typed");
            fh.Remove("email", "irina@example.org");
            A.Eq(1, fh.Data.Entries.Count);

            // cards
            A.True(CardTools.Luhn("4111111111111111"));
            A.False(CardTools.Luhn("4111111111111112"));
            A.Eq("Visa", CardTools.Brand("4111111111111111"));
            A.Eq("Mastercard", CardTools.Brand("5500000000000004"));
            A.Eq("Мир", CardTools.Brand("2200000000000004"));
            A.Eq((12, 2027), CardTools.ParseExpiry("12/27"));
            A.Eq((1, 2030), CardTools.ParseExpiry("01 / 2030"));
            A.Eq((0, 0), CardTools.ParseExpiry("13/27"));
            var cs = new CardStore(null, b => b.Select(x => (byte)(x ^ 0x5a)).ToArray(), b => b.Select(x => (byte)(x ^ 0x5a)).ToArray());
            var c = cs.Save("4111 1111 1111 1111", "IVAN PETROV", 12, 27);
            A.Eq("1111", c.Last4);
            A.Eq(2027, c.Year);
            A.False(c.Secret.Contains("4111"), "the number is kept encrypted");
            A.Eq("4111111111111111", cs.Reveal(c));
            A.True(cs.Has("4111-1111-1111-1111"));
            cs.Save("4111111111111111", "IVAN P", 1, 2028);
            A.Eq(1, cs.Data.Cards.Count, "the same card is updated");
            A.Eq("Visa •••• 1111", CardTools.Masked(cs.Data.Cards[0]));
            A.Eq("01/28", CardTools.Expiry(cs.Data.Cards[0]));

            // leaked passwords: SHA-1 of "password" = 5BAA61E4C9B93F3F0682250B6CF8331B7EE68FD8
            var (pre, suf) = PwnedPasswords.Split("password");
            A.Eq("5BAA6", pre);
            A.Eq("1E4C9B93F3F0682250B6CF8331B7EE68FD8", suf);
            A.Eq(9659365, PwnedPasswords.Count("0018A45C4D1DEF81644B54AB7F969B88D65:1\r\n1E4C9B93F3F0682250B6CF8331B7EE68FD8:9659365\r\n", suf));
            A.Eq(0, PwnedPasswords.Count("0018A45C4D1DEF81644B54AB7F969B88D65:1", suf));

            // AES-256-GCM (the GCM paper, test case 14) and a Chromium "v10" value
            var key = new byte[32];
            var nonce = new byte[12];
            var ct = Hex("cea7403d4d606b6e074ec5d3baf39d18");
            var tag = Hex("d0d1c8a799996bf0265b98b5d48ab919");
            var pt = GcmCipher.Decrypt(key, nonce, ct, tag);
            A.True(pt != null && pt.All(b => b == 0) && pt.Length == 16);
            tag[0] ^= 1;
            A.True(GcmCipher.Decrypt(key, nonce, ct, tag) == null, "a wrong tag is refused");
#if NET
            var k2 = Enumerable.Range(1, 32).Select(i => (byte)i).ToArray();
            var n2 = Enumerable.Range(7, 12).Select(i => (byte)i).ToArray();
            var plain = Encoding.UTF8.GetBytes("пароль-123 and a longer text over two blocks");
            var c2 = new byte[plain.Length];
            var t2 = new byte[16];
            using (var g = new System.Security.Cryptography.AesGcm(k2, 16)) g.Encrypt(n2, plain, c2, t2);
            var blob = Encoding.ASCII.GetBytes("v10").Concat(n2).Concat(c2).Concat(t2).ToArray();
            A.Eq("пароль-123 and a longer text over two blocks", ChromiumCrypto.Decrypt(blob, k2));
            A.Eq("v20", ChromiumCrypto.Version(Encoding.ASCII.GetBytes("v20xxxx")));
            A.True(ChromiumCrypto.Decrypt(Encoding.ASCII.GetBytes("v20").Concat(n2).Concat(c2).Concat(t2).ToArray(), k2) == null);
#endif
            var ls = "{\"os_crypt\":{\"encrypted_key\":\"" + Convert.ToBase64String(Encoding.ASCII.GetBytes("DPAPI").Concat(new byte[] { 1, 2, 3 }).ToArray()) + "\"}}";
            A.Eq(3, ChromiumCrypto.EncryptedKey(ls)!.Length);
            A.True(ChromiumCrypto.EncryptedKey("{}") == null);

            // efficiency mode
            A.True(Efficiency.Active("battery", true));
            A.False(Efficiency.Active("battery", false));
            A.True(Efficiency.Active("always", false));
            A.Eq(5, Efficiency.SleepMinutes(30, true));
            A.Eq(30, Efficiency.SleepMinutes(30, false));
            A.Eq(2, Efficiency.SleepMinutes(2, true));
        }
    }
}
