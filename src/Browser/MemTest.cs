using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using ArtCore.Browser.Core;

namespace ArtCore.Browser
{
    /// <summary>--memtest: what the main process keeps in memory, step by step, to %TEMP%\artcore_browser_memtest.txt.
    /// "own" is the number the Task Manager shows (private working set).</summary>
    public static class MemTest
    {
        public static bool On;
        public static readonly bool Old = Environment.GetEnvironmentVariable("ACB_OLD") == "1";

        [StructLayout(LayoutKind.Sequential)]
        struct Counters
        {
            public uint Size, Faults;
            public UIntPtr PeakWs, Ws, PeakPaged, Paged, PeakNonPaged, NonPaged, PageFile, PeakPageFile, Private, PrivateWs;
            public ulong SharedCommit;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct Region
        {
            public IntPtr Base, AllocationBase;
            public uint AllocationProtect, Partition;
            public UIntPtr Size;
            public uint State, Protect, Type, Pad;
        }

        [DllImport("kernel32.dll", EntryPoint = "K32GetProcessMemoryInfo")] static extern bool GetProcessMemoryInfo(IntPtr p, ref Counters c, uint size);
        [DllImport("kernel32.dll")] static extern IntPtr GetCurrentProcess();
        [DllImport("kernel32.dll")] static extern UIntPtr VirtualQuery(IntPtr a, out Region r, UIntPtr size);

        static readonly StringBuilder Log = new StringBuilder();

        /// <summary>The memory of this process as the Task Manager counts it, bytes (0: this Windows doesn't tell).</summary>
        public static long Own()
        {
            var c = new Counters { Size = (uint)Marshal.SizeOf(typeof(Counters)) };
            return GetProcessMemoryInfo(GetCurrentProcess(), ref c, c.Size) ? (long)c.PrivateWs.ToUInt64() : 0;
        }

        static double Mb(long b) => Math.Round(b / 1048576.0, 1);

        public static void Step(string name)
        {
            if (!On) return;
            var c = new Counters { Size = (uint)Marshal.SizeOf(typeof(Counters)) };
            GetProcessMemoryInfo(GetCurrentProcess(), ref c, c.Size);
            long mapped = 0;
            var big = new Dictionary<long, long>();
            long a = 0;
            int sz = Marshal.SizeOf(typeof(Region));
            while (VirtualQuery(new IntPtr(a), out var r, new UIntPtr((uint)sz)) != UIntPtr.Zero)
            {
                long n = (long)r.Size.ToUInt64();
                if (r.State == 0x1000)
                {
                    if (r.Type == 0x40000) mapped += n;
                    else if (r.Type == 0x20000) { big.TryGetValue(r.AllocationBase.ToInt64(), out var x); big[r.AllocationBase.ToInt64()] = x + n; }
                }
                a = r.Base.ToInt64() + n;
                if (a <= 0) break;
            }
            Log.AppendLine(string.Format("{0,-26} own {1,6}  private {2,6}  mapped {3,6}  .NET {4,5}  | {5}", name, Mb((long)c.PrivateWs.ToUInt64()), Mb((long)c.Private.ToUInt64()),
                Mb(mapped), Mb(GC.GetTotalMemory(false)), string.Join(" ", big.Values.OrderByDescending(x => x).Take(9).Select(x => Math.Round(x / 1048576.0, 1)))));
        }

        public static async void Run()
        {
            try
            {
                Step("dispatcher");
                App.Settings.CheckUpdates = false;
                var w = App.OpenWindow(false, null);
                for (int i = 0; i < 150 && !(w.Flyout.PageReady && w.Suggest.PageReady && Program.MarkOf("first page") > 0); i++) await Task.Delay(200);
                await Task.Delay(2000);
                Step("window, new tab");
                w.WindowState = WindowState.Maximized;
                await Task.Delay(3000);
                Step("maximized " + (int)w.ActualWidth + "x" + (int)w.ActualHeight);
                var err = await WebEnv.UpdateFiltersAsync(true);
                await Task.Delay(6000);
                Step("filter lists " + WebEnv.Filters.NetworkRules + (err.Count > 0 ? " " + err.Count + " errors" : ""));
                w.AddTab("https://en.wikipedia.org/wiki/Chromium_(web_browser)");
                await Task.Delay(8000);
                Step("a page");
                for (int i = 0; i < 6; i++)
                {
                    w.OpenFlyout(i % 2 == 0 ? "menu" : "history", default(System.Text.Json.JsonElement));
                    await Task.Delay(700);
                    w.Flyout.Hide();
                    await Task.Delay(300);
                }
                Step("menus opened");
                for (int i = 0; i < 24; i++)
                {
                    w.Active!.Navigate(new[] { "https://en.wikipedia.org/wiki/Web_browser", "https://www.bbc.com/", "https://github.com/", "https://edition.cnn.com/" }[i % 4]);
                    await Task.Delay(2500);
                    await w.CaptureThumb(w.Active);
                    if (i % 6 == 5) { var t = w.AddTab("https://example.com/"); await Task.Delay(1200); w.CloseTab(t); }
                    if (i % 8 == 7) Step((i + 1) + " pages");
                }
                await Task.Delay(8000);
                Step("8 s later");
                w.ShellView.HorizontalAlignment = HorizontalAlignment.Left;
                w.ShellView.VerticalAlignment = VerticalAlignment.Top;
                w.ShellView.Width = 3840;
                w.ShellView.Height = 2100;
                await Task.Delay(8000);
                Step("the frame of a 4K screen " + w.Frame.Bytes / 1048576 + " MB, " + w.Frame.Strips);
                GCSettings.LargeObjectHeapCompactionMode = GCLargeObjectHeapCompactionMode.CompactOnce;
                GC.Collect();
                GC.WaitForPendingFinalizers();
                GC.Collect();
                await Task.Delay(2000);
                Step("garbage collected");
                w.ShellView.Visibility = Visibility.Collapsed;
                await Task.Delay(1500);
                GC.Collect();
                Step("(frame hidden)");
                Log.AppendLine("all: " + string.Join(", ", TaskStats.Processes().Select(x => x.name + " " + x.mb)));
            }
            catch (Exception ex) { Log.AppendLine(ex.ToString()); }
            File.AppendAllText(Path.Combine(Path.GetTempPath(), "artcore_browser_memtest.txt"),
                "== " + (Environment.GetEnvironmentVariable("ACB_NAME") ?? "as it is") + Environment.NewLine + Log + Environment.NewLine);
            Environment.Exit(0);
        }
    }
}
