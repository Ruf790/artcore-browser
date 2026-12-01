using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using ArtCore.Browser.Core;

namespace ArtCore.Browser.Tests
{
    [AttributeUsage(AttributeTargets.Method)]
    sealed class TestAttribute : Attribute { }

    static class A
    {
        public static void True(bool v, string what = "") { if (!v) throw new Exception("expected true " + what); }
        public static void False(bool v, string what = "") { if (v) throw new Exception("expected false " + what); }
        public static void Throws(Action a, string what = "")
        {
            try { a(); } catch (Exception) { return; }
            throw new Exception("expected an exception " + what);
        }
        public static void Eq<T>(T expected, T actual, string what = "")
        {
            if (!EqualityComparer<T>.Default.Equals(expected, actual))
                throw new Exception($"expected <{expected}> got <{actual}> {what}");
        }
    }

    static partial class Program
    {
        static int Main(string[] args)
        {
            var tmp = Path.Combine(Path.GetTempPath(), "acb-tests-" + Guid.NewGuid().ToString("N").Substring(0, 8));
            Directory.CreateDirectory(tmp);
            AppPaths.Override(tmp);
            int pass = 0, fail = 0;
            var filter = args.Length > 0 ? args[0] : "";
            foreach (var t in typeof(Program).Assembly.GetTypes())
            foreach (var m in t.GetMethods(BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public))
            {
                if (m.GetCustomAttribute<TestAttribute>() == null) continue;
                var name = t.Name + "." + m.Name;
                if (filter.Length > 0 && name.IndexOf(filter, StringComparison.OrdinalIgnoreCase) < 0) continue;
                try
                {
                    Loc.SetLanguage("ru");
                    m.Invoke(null, null);
                    pass++;
                    Console.WriteLine("ok   " + name);
                }
                catch (TargetInvocationException e)
                {
                    fail++;
                    Console.WriteLine("FAIL " + name + ": " + e.InnerException?.Message);
                    Console.WriteLine(e.InnerException?.StackTrace);
                }
            }
            try { Directory.Delete(tmp, true); } catch (Exception) { }
            Console.WriteLine($"{pass} passed, {fail} failed");
            return fail == 0 && pass > 0 ? 0 : 1;
        }

        /// <summary>The repository root (where setup.iss is).</summary>
        public static string Root()
        {
            var d = new DirectoryInfo(AppContext.BaseDirectory);
            while (d != null && !File.Exists(Path.Combine(d.FullName, "setup.iss"))) d = d.Parent;
            if (d == null) throw new Exception("repo root not found");
            return d.FullName;
        }
    }
}
