using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading;
using System.Threading.Tasks;

namespace ArtCore.Browser.Core
{
    /// <summary>3.1: the browser's own download engine. A file is fetched in several parts at once (HTTP ranges), kept in
    /// "name.acpart" with its progress in "name.acpart.json", so a paused download — even after the browser was closed —
    /// continues where it stopped. All downloads share one speed limit. A server that does not answer as expected
    /// before the first byte makes it hand the download back to Chromium (<see cref="FastResult.NotSupported"/>).</summary>
    public sealed class FastDownload
    {
        public const string PartSuffix = ".acpart";
        const int Buffer = 64 * 1024;
        const long MinSegment = 1024 * 1024;        // never split into parts smaller than 1 MB
        const int Retries = 6;

        public string Url { get; }
        public string FinalPath { get; private set; }
        public string PartPath => FinalPath + PartSuffix;
        public string StatePath => PartPath + ".json";
        public Dictionary<string, string> Headers { get; } = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        public int Threads { get; set; } = 4;

        /// <summary>-1 while unknown.</summary>
        public long Total { get; private set; } = -1;
        public long Received { get { lock (_lock) return _job?.Segments.Sum(s => s.Done) ?? _plain; } }
        public bool Resumable { get; private set; }
        public int ActiveStreams => Volatile.Read(ref _active);
        public string Error { get; private set; } = "";
        public string ContentType { get; private set; } = "";

        readonly HttpClient _http;
        readonly object _lock = new object();
        FastJobState? _job;
        readonly HashSet<FastSegment> _busy = new HashSet<FastSegment>();
        long _plain;
        int _active;

        public FastDownload(HttpClient http, string url, string finalPath)
        {
            _http = http;
            Url = url;
            FinalPath = finalPath;
        }

        /// <summary>An HttpClient for downloads: no automatic cookies (the browser's are sent by hand), redirects followed.</summary>
        public static HttpClient CreateClient()
        {
            var h = new HttpClientHandler { UseCookies = false, AllowAutoRedirect = true, AutomaticDecompression = DecompressionMethods.None };
            return new HttpClient(h) { Timeout = System.Threading.Timeout.InfiniteTimeSpan };
        }

        HttpRequestMessage Request(long from, long to)
        {
            var r = new HttpRequestMessage(HttpMethod.Get, Url);
            foreach (var kv in Headers)
                if (!r.Headers.TryAddWithoutValidation(kv.Key, kv.Value)) { }
            if (from >= 0) r.Headers.Range = new RangeHeaderValue(from, to >= 0 ? to : (long?)null);
            return r;
        }

        /// <summary>Downloads (or continues) the file. Cancelling the token pauses it: the part file and its progress stay.</summary>
        public async Task<FastResult> Run(CancellationToken ct)
        {
            Error = "";
            try
            {
                var saved = FastJobState.Load(StatePath);
                if (saved != null && saved.Url == Url && File.Exists(PartPath) && saved.Total > 0 && new FileInfo(PartPath).Length == saved.Total)
                {
                    lock (_lock) _job = saved;
                    Total = saved.Total;
                    Resumable = true;
                    return await Segmented(ct).ConfigureAwait(false);
                }
                return await Probe(ct).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                SaveState();
                return FastResult.Paused;
            }
            catch (Exception ex)
            {
                Error = ex.Message;
                SaveState();
                return Received > 0 ? FastResult.Failed : FastResult.NotSupported;
            }
        }

        /// <summary>The first request asks for one byte: a server that answers 206 with the size can give parts.</summary>
        async Task<FastResult> Probe(CancellationToken ct)
        {
            var resp = await _http.SendAsync(Request(0, 0), HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
            try
            {
                ContentType = resp.Content.Headers.ContentType?.MediaType ?? "";
                if (resp.StatusCode == HttpStatusCode.PartialContent && resp.Content.Headers.ContentRange?.Length is long len && len > 0)
                {
                    resp.Dispose();
                    Total = len;
                    Resumable = true;
                    var job = new FastJobState { Url = Url, Total = len, Segments = Split(len, Math.Max(1, Threads)) };
                    lock (_lock) _job = job;
                    using (var f = new FileStream(PartPath, FileMode.Create, FileAccess.Write, FileShare.ReadWrite)) f.SetLength(len);
                    SaveState();
                    return await Segmented(ct).ConfigureAwait(false);
                }
                if (resp.StatusCode == HttpStatusCode.OK)
                {
                    // no parts: one stream from this very answer (it cannot continue after a pause)
                    Total = resp.Content.Headers.ContentLength ?? -1;
                    Resumable = false;
                    return await Plain(resp, ct).ConfigureAwait(false);
                }
                Error = ((int)resp.StatusCode).ToString() + " " + resp.ReasonPhrase;
                return FastResult.NotSupported;
            }
            finally { resp.Dispose(); }
        }

        public static List<FastSegment> Split(long total, int threads)
        {
            int n = (int)Math.Max(1, Math.Min(threads, total / MinSegment));
            var list = new List<FastSegment>();
            long size = total / n;
            for (int i = 0; i < n; i++)
            {
                long start = i * size, end = i == n - 1 ? total - 1 : (i + 1) * size - 1;
                list.Add(new FastSegment { Start = start, End = end });
            }
            return list;
        }

        async Task<FastResult> Plain(HttpResponseMessage resp, CancellationToken ct)
        {
            Interlocked.Increment(ref _active);
            try
            {
                _plain = 0;
                using (var src = await resp.Content.ReadAsStreamAsync().ConfigureAwait(false))
                using (var dst = new FileStream(PartPath, FileMode.Create, FileAccess.Write, FileShare.Read, Buffer, true))
                {
                    var buf = new byte[Buffer];
                    while (true)
                    {
                        int n = await src.ReadAsync(buf, 0, buf.Length, ct).ConfigureAwait(false);
                        if (n <= 0) break;
                        await SpeedLimiter.Shared.Take(n, ct).ConfigureAwait(false);
                        await dst.WriteAsync(buf, 0, n, ct).ConfigureAwait(false);
                        Interlocked.Add(ref _plain, n);
                    }
                }
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                TryDelete(PartPath);
                _plain = 0;
                return FastResult.Paused;
            }
            finally { Interlocked.Decrement(ref _active); }
            if (Total > 0 && _plain != Total) { Error = "incomplete"; return FastResult.Failed; }
            Total = _plain;
            return Finish();
        }

        async Task<FastResult> Segmented(CancellationToken ct)
        {
            using (var saver = CancellationTokenSource.CreateLinkedTokenSource(ct))
            {
                var saving = SaveLoop(saver.Token);
                var workers = new List<Task<bool>>();
                int want = Math.Max(1, Threads);
                lock (_lock) _busy.Clear();
                for (int i = 0; i < want; i++)
                {
                    var s = Next();     // an untouched part first; then half of the biggest part left
                    if (s == null) break;
                    workers.Add(Worker(s, ct));
                }
                bool[] ok;
                try { ok = await Task.WhenAll(workers).ConfigureAwait(false); }
                finally
                {
                    saver.Cancel();
                    try { await saving.ConfigureAwait(false); } catch (Exception) { }
                }
                ct.ThrowIfCancellationRequested();
                SaveState();
                bool done;
                lock (_lock) done = _job!.Segments.All(s => s.Finished);
                if (!done) { if (Error.Length == 0) Error = "incomplete"; return FastResult.Failed; }
                return Finish();
            }
        }

        /// <summary>The next part for a worker: one nobody fetches yet, else half of the biggest part left (null: nothing to do).</summary>
        FastSegment? Next()
        {
            lock (_lock)
            {
                var free = _job!.Segments.FirstOrDefault(s => !s.Finished && !_busy.Contains(s));
                if (free != null) { _busy.Add(free); return free; }
                var tail = Steal();
                if (tail != null) _busy.Add(tail);
                return tail;
            }
        }

        /// <summary>Half of the biggest part still being fetched (null: nothing worth splitting). Called under the lock.</summary>
        FastSegment? Steal()
        {
            lock (_lock)
            {
                var job = _job!;
                var big = job.Segments.Where(s => !s.Finished).OrderByDescending(s => s.Left).FirstOrDefault();
                if (big == null || big.Left < MinSegment * 2) return null;
                long pos = big.Start + big.Done;
                long mid = pos + big.Left / 2;
                var tail = new FastSegment { Start = mid, End = big.End };
                big.End = mid - 1;
                job.Segments.Add(tail);
                job.Segments.Sort((a, b) => a.Start.CompareTo(b.Start));
                return tail;
            }
        }

        async Task<bool> Worker(FastSegment first, CancellationToken ct)
        {
            Interlocked.Increment(ref _active);
            try
            {
                for (var seg = first; seg != null; seg = Next())
                {
                    bool ok = await Fetch(seg, ct).ConfigureAwait(false);
                    lock (_lock) _busy.Remove(seg);
                    if (!ok) return false;
                }
                return true;
            }
            finally { Interlocked.Decrement(ref _active); }
        }

        /// <summary>One part, with retries; its end may move while it runs (another worker took the tail).</summary>
        async Task<bool> Fetch(FastSegment seg, CancellationToken ct)
        {
            var buf = new byte[Buffer];
            for (int attempt = 0; ; attempt++)
            {
                long pos, end;
                lock (_lock) { pos = seg.Start + seg.Done; end = seg.End; }
                if (pos > end) return true;
                try
                {
                    using (var resp = await _http.SendAsync(Request(pos, end), HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false))
                    {
                        if (resp.StatusCode != HttpStatusCode.PartialContent) throw new IOException("HTTP " + (int)resp.StatusCode);
                        using (var src = await resp.Content.ReadAsStreamAsync().ConfigureAwait(false))
                        using (var dst = new FileStream(PartPath, FileMode.Open, FileAccess.Write, FileShare.ReadWrite, Buffer, true))
                        {
                            dst.Position = pos;
                            while (true)
                            {
                                long left;
                                lock (_lock) left = seg.End - (seg.Start + seg.Done) + 1;
                                if (left <= 0) break;
                                int n = await src.ReadAsync(buf, 0, (int)Math.Min(buf.Length, left), ct).ConfigureAwait(false);
                                if (n <= 0) break;
                                await SpeedLimiter.Shared.Take(n, ct).ConfigureAwait(false);
                                await dst.WriteAsync(buf, 0, n, ct).ConfigureAwait(false);
                                lock (_lock) seg.Done += n;
                                attempt = 0;
                            }
                        }
                    }
                    lock (_lock) if (seg.Finished) return true;
                }
                catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
                catch (Exception ex)
                {
                    Error = ex.Message;
                    if (attempt >= Retries) return false;
                    await Task.Delay(TimeSpan.FromSeconds(Math.Min(30, 1 << attempt)), ct).ConfigureAwait(false);
                }
            }
        }

        async Task SaveLoop(CancellationToken ct)
        {
            while (!ct.IsCancellationRequested)
            {
                await Task.Delay(1000, ct).ConfigureAwait(false);
                SaveState();
            }
        }

        void SaveState()
        {
            FastJobState? copy;
            lock (_lock)
            {
                if (_job == null) return;
                copy = new FastJobState { Url = _job.Url, Total = _job.Total, Segments = _job.Segments.Select(s => s.Clone()).ToList() };
            }
            try { copy.Save(StatePath); } catch (Exception) { }
        }

        FastResult Finish()
        {
            var dir = Path.GetDirectoryName(FinalPath) ?? ".";
            if (File.Exists(FinalPath)) FinalPath = DownloadFiles.UniquePath(dir, Path.GetFileName(FinalPath));
            File.Move(PartPath, FinalPath);
            TryDelete(StatePath);
            return FastResult.Completed;
        }

        /// <summary>Removes what an unfinished download left (cancel).</summary>
        public void Discard()
        {
            TryDelete(PartPath);
            TryDelete(StatePath);
        }

        static void TryDelete(string p)
        {
            try { if (File.Exists(p)) File.Delete(p); } catch (Exception) { }
        }
    }

    public enum FastResult { Completed, Paused, Failed, NotSupported }

    public sealed class FastSegment
    {
        public long Start { get; set; }
        public long End { get; set; }       // inclusive
        public long Done { get; set; }
        [System.Text.Json.Serialization.JsonIgnore] public long Left => End - Start + 1 - Done;
        [System.Text.Json.Serialization.JsonIgnore] public bool Finished => Left <= 0;
        public FastSegment Clone() => new FastSegment { Start = Start, End = End, Done = Done };
    }

    /// <summary>What "name.acpart.json" keeps: enough to continue a download after a restart.</summary>
    public sealed class FastJobState
    {
        public string Url { get; set; } = "";
        public long Total { get; set; }
        public List<FastSegment> Segments { get; set; } = new List<FastSegment>();

        public static FastJobState? Load(string path)
        {
            try { return File.Exists(path) ? System.Text.Json.JsonSerializer.Deserialize<FastJobState>(File.ReadAllText(path)) : null; }
            catch (Exception) { return null; }
        }

        public void Save(string path)
        {
            var tmp = path + ".tmp";
            File.WriteAllText(tmp, System.Text.Json.JsonSerializer.Serialize(this));
            if (File.Exists(path)) File.Delete(path);
            File.Move(tmp, path);
        }
    }

    /// <summary>One speed limit for all downloads (token bucket, bytes per second; 0 = no limit).</summary>
    public sealed class SpeedLimiter
    {
        public static readonly SpeedLimiter Shared = new SpeedLimiter();
        readonly object _lock = new object();
        long _rate;
        double _tokens;
        DateTime _last = DateTime.UtcNow;

        public long BytesPerSecond { get { lock (_lock) return _rate; } set { lock (_lock) { _rate = Math.Max(0, value); _tokens = 0; _last = DateTime.UtcNow; } } }

        public async Task Take(int bytes, CancellationToken ct)
        {
            while (true)
            {
                TimeSpan wait;
                lock (_lock)
                {
                    if (_rate <= 0) return;
                    var now = DateTime.UtcNow;
                    _tokens = Math.Min(_rate, _tokens + (now - _last).TotalSeconds * _rate);   // at most one second of burst
                    _last = now;
                    if (_tokens >= bytes || _tokens >= _rate) { _tokens -= bytes; return; }
                    wait = TimeSpan.FromSeconds(Math.Min(1.0, (bytes - _tokens) / _rate));
                }
                await Task.Delay(wait < TimeSpan.FromMilliseconds(5) ? TimeSpan.FromMilliseconds(5) : wait, ct).ConfigureAwait(false);
            }
        }
    }
}
