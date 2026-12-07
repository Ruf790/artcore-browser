using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using ArtCore.Browser.Core;

namespace ArtCore.Browser.Tests
{
    static partial class Program
    {
        /// <summary>A tiny HTTP server for one file: ranges on/off, a pause per chunk, and failures on some requests.</summary>
        sealed class FileServer : IDisposable
        {
            readonly HttpListener _l = new HttpListener();
            readonly byte[] _data;
            public bool Ranges = true;
            public int DelayMs;
            public int FailEvery;           // every N-th range request breaks after half its bytes
            public int Requests, MaxParallel;
            int _now;
            public string Url { get; }

            public FileServer(byte[] data)
            {
                _data = data;
                var probe = new TcpListener(IPAddress.Loopback, 0);
                probe.Start();
                int port = ((IPEndPoint)probe.LocalEndpoint).Port;
                probe.Stop();
                Url = "http://127.0.0.1:" + port + "/file.bin";
                _l.Prefixes.Add("http://127.0.0.1:" + port + "/");
                _l.Start();
                Task.Run(Loop);
            }

            async Task Loop()
            {
                while (_l.IsListening)
                {
                    HttpListenerContext c;
                    try { c = await _l.GetContextAsync(); } catch (Exception) { return; }
                    _ = Task.Run(() => Serve(c));
                }
            }

            async Task Serve(HttpListenerContext c)
            {
                int n = Interlocked.Increment(ref Requests);
                int now = Interlocked.Increment(ref _now);
                lock (this) MaxParallel = Math.Max(MaxParallel, now);
                try
                {
                    long from = 0, to = _data.Length - 1;
                    var range = c.Request.Headers["Range"];
                    bool partial = Ranges && range != null && range.StartsWith("bytes=");
                    if (partial)
                    {
                        var p = range!.Substring(6).Split('-');
                        from = long.Parse(p[0]);
                        if (p[1].Length > 0) to = Math.Min(long.Parse(p[1]), _data.Length - 1);
                        c.Response.StatusCode = 206;
                        c.Response.AddHeader("Content-Range", $"bytes {from}-{to}/{_data.Length}");
                    }
                    c.Response.ContentType = "application/octet-stream";
                    long len = to - from + 1;
                    c.Response.ContentLength64 = len;
                    bool breakIt = partial && FailEvery > 0 && n % FailEvery == 0 && len > 1;
                    long send = breakIt ? len / 2 : len;
                    var o = c.Response.OutputStream;
                    for (long pos = 0; pos < send; pos += 32 * 1024)
                    {
                        int k = (int)Math.Min(32 * 1024, send - pos);
                        await o.WriteAsync(_data, (int)(from + pos), k);
                        if (DelayMs > 0) await Task.Delay(DelayMs);
                    }
                    if (breakIt) { c.Response.Abort(); return; }
                    c.Response.Close();
                }
                catch (Exception) { try { c.Response.Abort(); } catch (Exception) { } }
                finally { Interlocked.Decrement(ref _now); }
            }

            public void Dispose() { try { _l.Stop(); } catch (Exception) { } }
        }

        static byte[] Payload(int size)
        {
            var b = new byte[size];
            new Random(42).NextBytes(b);
            return b;
        }

        static string TmpFile(string name)
        {
            var d = Path.Combine(Path.GetTempPath(), "acb-dl-" + Guid.NewGuid().ToString("N").Substring(0, 8));
            Directory.CreateDirectory(d);
            return Path.Combine(d, name);
        }

        [Test]
        static void FastDownloadInParts()
        {
            var data = Payload(9 * 1024 * 1024 + 123);
            using (var srv = new FileServer(data) { DelayMs = 1 })
            using (var http = FastDownload.CreateClient())
            {
                var path = TmpFile("big.bin");
                var d = new FastDownload(http, srv.Url, path) { Threads = 4 };
                var r = d.Run(CancellationToken.None).GetAwaiter().GetResult();
                A.Eq(FastResult.Completed, r, d.Error);
                A.True(d.Resumable, "the server gives ranges");
                A.True(srv.MaxParallel >= 3, "several parts at once, got " + srv.MaxParallel);
                A.True(File.ReadAllBytes(path).SequenceEqual(data), "the file is the same byte for byte");
                A.False(File.Exists(path + FastDownload.PartSuffix), "no part file left");
                A.False(File.Exists(path + FastDownload.PartSuffix + ".json"), "no progress file left");
            }
        }

        [Test]
        static void FastDownloadRetriesBrokenParts()
        {
            var data = Payload(6 * 1024 * 1024);
            using (var srv = new FileServer(data) { FailEvery = 3 })
            using (var http = FastDownload.CreateClient())
            {
                var path = TmpFile("flaky.bin");
                var d = new FastDownload(http, srv.Url, path) { Threads = 3 };
                var r = d.Run(CancellationToken.None).GetAwaiter().GetResult();
                A.Eq(FastResult.Completed, r, d.Error);
                A.True(File.ReadAllBytes(path).SequenceEqual(data), "broken answers are continued, not corrupted");
            }
        }

        [Test]
        static void FastDownloadPausesAndContinuesAfterRestart()
        {
            var data = Payload(8 * 1024 * 1024);
            using (var srv = new FileServer(data) { DelayMs = 4 })
            using (var http = FastDownload.CreateClient())
            {
                var path = TmpFile("resume.bin");
                var d = new FastDownload(http, srv.Url, path) { Threads = 4 };
                using (var cts = new CancellationTokenSource())
                {
                    var run = d.Run(cts.Token);
                    while (d.Received < 1024 * 1024) Thread.Sleep(20);
                    cts.Cancel();
                    A.Eq(FastResult.Paused, run.GetAwaiter().GetResult());
                }
                long got = d.Received;
                A.True(got > 0 && got < data.Length, "part of the file was fetched");
                A.True(File.Exists(path + FastDownload.PartSuffix + ".json"), "progress is kept for a restart");
                int before = srv.Requests;
                srv.DelayMs = 0;
                // "after a restart": a new object knows nothing but the files on disk
                var again = new FastDownload(http, srv.Url, path) { Threads = 4 };
                var r = again.Run(CancellationToken.None).GetAwaiter().GetResult();
                A.Eq(FastResult.Completed, r, again.Error);
                A.True(File.ReadAllBytes(path).SequenceEqual(data), "the continued file is whole");
            }
        }

        [Test]
        static void FastDownloadWithoutRanges()
        {
            var data = Payload(3 * 1024 * 1024 + 7);
            using (var srv = new FileServer(data) { Ranges = false })
            using (var http = FastDownload.CreateClient())
            {
                var path = TmpFile("plain.bin");
                var d = new FastDownload(http, srv.Url, path) { Threads = 4 };
                var r = d.Run(CancellationToken.None).GetAwaiter().GetResult();
                A.Eq(FastResult.Completed, r, d.Error);
                A.False(d.Resumable, "no ranges: one stream");
                A.Eq(1, srv.Requests, "the probe's answer itself is the download");
                A.True(File.ReadAllBytes(path).SequenceEqual(data));
            }
        }

        [Test]
        static void FastDownloadHandsBackErrors()
        {
            using (var http = FastDownload.CreateClient())
            {
                var d = new FastDownload(http, "http://127.0.0.1:1/none.bin", TmpFile("none.bin"));
                A.Eq(FastResult.NotSupported, d.Run(CancellationToken.None).GetAwaiter().GetResult(), "no server: Chromium tries instead");
            }
        }

        [Test]
        static void FastDownloadSpeedLimit()
        {
            var data = Payload(1024 * 1024);
            using (var srv = new FileServer(data))
            using (var http = FastDownload.CreateClient())
            {
                SpeedLimiter.Shared.BytesPerSecond = 512 * 1024;
                try
                {
                    var sw = System.Diagnostics.Stopwatch.StartNew();
                    var d = new FastDownload(http, srv.Url, TmpFile("slow.bin")) { Threads = 2 };
                    A.Eq(FastResult.Completed, d.Run(CancellationToken.None).GetAwaiter().GetResult(), d.Error);
                    // 1 MB at 512 KB/s: the first second is a burst, so at least ~1 s in all
                    A.True(sw.Elapsed.TotalSeconds >= 0.9, "limited, took " + sw.Elapsed.TotalSeconds);
                }
                finally { SpeedLimiter.Shared.BytesPerSecond = 0; }
            }
        }

        [Test]
        static void FastDownloadSplit()
        {
            var parts = FastDownload.Split(10 * 1024 * 1024, 4);
            A.Eq(4, parts.Count);
            A.Eq(0L, parts[0].Start);
            A.Eq(10L * 1024 * 1024 - 1, parts[3].End);
            for (int i = 1; i < parts.Count; i++) A.Eq(parts[i - 1].End + 1, parts[i].Start, "no gaps, no overlaps");
            A.Eq(1, FastDownload.Split(500 * 1024, 8).Count, "a small file is one part");
        }
    }
}
