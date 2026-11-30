using System;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace ArtCore.Browser.Core
{
    /// <summary>JSON files written atomically (temp file + replace), so a crash never leaves half a file.</summary>
    public static class JsonFile
    {
        public static readonly JsonSerializerOptions Options = new JsonSerializerOptions
        {
            WriteIndented = true,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
            ReadCommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true,
            NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals,
        };

        public static T Load<T>(string path) where T : new()
        {
            try
            {
                if (File.Exists(path))
                {
                    var v = JsonSerializer.Deserialize<T>(File.ReadAllText(path, Encoding.UTF8), Options);
                    if (v != null) return v;
                }
            }
            catch (Exception)
            {
                // a damaged file: keep a copy for the user and start clean
                try { File.Copy(path, path + ".broken", true); } catch (Exception) { }
            }
            return new T();
        }

        public static void Save<T>(string path, T value)
        {
            var dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            var tmp = path + ".tmp";
            File.WriteAllText(tmp, JsonSerializer.Serialize(value, Options), new UTF8Encoding(false));
            if (File.Exists(path)) File.Replace(tmp, path, null);
            else File.Move(tmp, path);
        }
    }
}
