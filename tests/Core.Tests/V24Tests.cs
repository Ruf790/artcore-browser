using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using ArtCore.Browser.Core;

namespace ArtCore.Browser.Tests
{
    static partial class Program
    {
        static byte[] Varint(int v)
        {
            var r = new List<byte>();
            while (v >= 0x80) { r.Add((byte)(v | 0x80)); v >>= 7; }
            r.Add((byte)v);
            return r.ToArray();
        }

        static byte[] Field(int field, byte[] value) => Varint(field << 3 | 2).Concat(Varint(value.Length)).Concat(value).ToArray();

        [Test]
        static void ExtensionsCrx()
        {
            A.Eq("cjpalhdlnbpafiamejdnhcphjbkeiagm", Extensions.IdFromInput("https://chromewebstore.google.com/detail/ublock-origin/cjpalhdlnbpafiamejdnhcphjbkeiagm?hl=ru"));
            A.Eq("cjpalhdlnbpafiamejdnhcphjbkeiagm", Extensions.IdFromInput("https://chrome.google.com/webstore/detail/cjpalhdlnbpafiamejdnhcphjbkeiagm"));
            A.Eq("cjpalhdlnbpafiamejdnhcphjbkeiagm", Extensions.IdFromInput(" cjpalhdlnbpafiamejdnhcphjbkeiagm "));
            A.Eq("", Extensions.IdFromInput("https://example.com/"));
            A.True(Extensions.IsStoreDetail("https://chromewebstore.google.com/detail/x/cjpalhdlnbpafiamejdnhcphjbkeiagm"));

            // a CRX3 with one key and a zip with a localized name
            var key = Encoding.ASCII.GetBytes("a public key for the test, not a real one");
            byte[] zip;
            using (var ms = new MemoryStream())
            {
                using (var z = new ZipArchive(ms, ZipArchiveMode.Create, true))
                {
                    void Put(string name, string text) { using (var w = new StreamWriter(z.CreateEntry(name).Open())) w.Write(text); }
                    Put("manifest.json", "{ // comment\n\"manifest_version\": 3, \"name\": \"__MSG_appName__\", \"version\": \"1.2.3\", \"default_locale\": \"en\"," +
                                         "\"action\": {\"default_popup\": \"popup.html\"}, \"options_ui\": {\"page\": \"opt.html\"}, \"icons\": {\"16\": \"i16.png\", \"48\": \"i48.png\"}}");
                    Put("_locales/en/messages.json", "{\"appName\": {\"message\": \"Test Blocker\"}}");
                    Put("_metadata/verified_contents.json", "[]");
                    Put("js/a.js", "1");
                }
                zip = ms.ToArray();
            }
            var header = Field(2, Field(1, key).Concat(Field(2, new byte[] { 1, 2, 3 })).ToArray());
            var crx = Encoding.ASCII.GetBytes("Cr24").Concat(BitConverter.GetBytes(3)).Concat(BitConverter.GetBytes(header.Length)).Concat(header).Concat(zip).ToArray();
            var (keys, z2) = Extensions.ReadCrx(crx);
            A.Eq(1, keys.Count);
            A.Eq(zip.Length, z2.Length);

            var root = Path.Combine(Path.GetTempPath(), "acb-ext-test-" + Guid.NewGuid().ToString("N"));
            try
            {
                var id = Extensions.IdFromBytes(key);
                A.Eq(32, id.Length);
                A.True(id.All(c => c >= 'a' && c <= 'p'));
                var info = Extensions.InstallCrx(root, crx, id);
                A.Eq(id, info.Id);
                A.Eq("Test Blocker", info.Name);
                A.Eq("1.2.3", info.Version);
                A.Eq("popup.html", info.Popup);
                A.Eq("opt.html", info.Options);
                A.Eq("i48.png", info.Icon);
                A.Eq(3, info.ManifestVersion);
                A.True(File.Exists(Path.Combine(info.Path, "js", "a.js")));
                A.True(!Directory.Exists(Path.Combine(info.Path, "_metadata")), "the store's _metadata goes away");
                A.True(File.ReadAllText(Path.Combine(info.Path, "manifest.json")).Contains(Convert.ToBase64String(key)), "the key keeps the ID");
                A.Eq(1, Extensions.LoadList(new[] { info }).Count);
                info.Enabled = false;
                A.Eq(0, Extensions.LoadList(new[] { info }).Count);

                // an unpacked folder: copied, ID from the copy's path
                var src = Path.Combine(root, "src");
                Directory.CreateDirectory(src);
                File.WriteAllText(Path.Combine(src, "manifest.json"), "{\"manifest_version\": 3, \"name\": \"Mine\", \"version\": \"0.1\"}");
                var mine = Extensions.InstallFolder(root, src);
                A.Eq("Mine", mine.Name);
                A.Eq(Extensions.IdFromPath(mine.Path), mine.Id);
                A.True(mine.Path != src && File.Exists(Path.Combine(mine.Path, "manifest.json")));
            }
            finally { try { Directory.Delete(root, true); } catch (Exception) { } }

            A.Throws(() => Extensions.ReadCrx(Encoding.ASCII.GetBytes("nonsense nonsense")));
        }
    }
}
