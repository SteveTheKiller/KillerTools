using System.Diagnostics;
using System.Net;
using System.Security.Cryptography;

namespace KillerTools.Engine.Network;

/// <summary>
/// The speed of one direction in megabits per second. EndedEarly means that the test reached its data limit before its time was over.
/// LoadedLatency is the median round trip in milliseconds while the data moves, or null when the test was too short for one. Far above the idle latency, it means calls and games stall during a transfer.
/// </summary>
public sealed record InternetSpeedDirection(double Mbps, bool EndedEarly, double? LoadedLatency);

/// <summary>Latency is the median round trip to the server in milliseconds, and Jitter the average difference from one round trip to the next, both on the idle line.</summary>
public sealed record InternetSpeedResult(string Server, double Latency, double Jitter, InternetSpeedDirection Download, InternetSpeedDirection Upload);

/// <summary>
/// Measures the connection to Cloudflare's nearest server, the way the website's Speed Test does. It takes about 30 seconds and moves up to 125 MB down and 75 MB up.
/// </summary>
public static class InternetSpeedTest
{
    // Cloudflare's public speed server, with the limits KillerScan keeps for it as well.
    private const string Server = "https://speed.cloudflare.com";
    private const int Connections = 2;
    // The sizes Cloudflare's own test uses. The server refuses some others, such as 16 MB, from anything that isn't a web page.
    private static readonly int[] DownloadSizes = [1_000_000, 10_000_000, 25_000_000];
    private static readonly int[] UploadSizes = [1_000_000, 10_000_000];
    // After about 350 MB the server asks for a pause of an hour.
    private const long MaxDownload = 125_000_000, MaxUpload = 75_000_000;
    private const int Pings = 5;
    private const int PartSize = 65_536;
    private static readonly TimeSpan PingTimeout = TimeSpan.FromSeconds(10);

    public static Task<InternetSpeedResult> RunAsync(HttpClient? client = null, CancellationToken cancellationToken = default) =>
        RunAsync(client, TimeSpan.FromSeconds(3), TimeSpan.FromSeconds(10), cancellationToken);

    internal static async Task<InternetSpeedResult> RunAsync(HttpClient? client, TimeSpan warmup, TimeSpan measured, CancellationToken cancellationToken)
    {
        // A new client for each test, so nothing from an earlier one is still open. Its third connection times the latency under load.
        using var own = client is null ? new HttpClient(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false, MaxConnectionsPerServer = Connections + 1 }) { Timeout = Timeout.InfiniteTimeSpan } : null;
        client ??= own!;
        var (latency, jitter) = await MeasureLatencyAsync(client, cancellationToken).ConfigureAwait(false);
        var download = await MeasureSpeedAsync((size, count, token) => DownloadAsync(client, size, count, token), token => PingAsync(client, token), DownloadSizes, MaxDownload, warmup, measured, cancellationToken).ConfigureAwait(false);
        // Random, because anything on the way could shrink an empty upload.
        var payload = RandomNumberGenerator.GetBytes(1_048_576);
        var upload = await MeasureSpeedAsync((size, count, token) => UploadAsync(client, payload, size, count, token), token => PingAsync(client, token), UploadSizes, MaxUpload, warmup, measured, cancellationToken).ConfigureAwait(false);
        return new(Server, latency, jitter, download, upload);
    }

    private static async Task<(double Latency, double Jitter)> MeasureLatencyAsync(HttpClient client, CancellationToken cancellationToken)
    {
        // The first one opens the connection, so it isn't counted.
        await PingAsync(client, cancellationToken).ConfigureAwait(false);
        var times = new double[Pings];
        for (var index = 0; index < Pings; index++)
        {
            await Task.Delay(250, cancellationToken).ConfigureAwait(false);
            var start = Stopwatch.GetTimestamp();
            await PingAsync(client, cancellationToken).ConfigureAwait(false);
            times[index] = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        }
        return (times.Order().ElementAt(Pings / 2), times.Zip(times.Skip(1), (first, second) => System.Math.Abs(second - first)).Average());
    }

    private static async Task PingAsync(HttpClient client, CancellationToken cancellationToken)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(PingTimeout);
        try
        {
            using var response = await client.GetAsync($"{Server}/__down?bytes=0", deadline.Token).ConfigureAwait(false);
            Check(response);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested) { throw new HttpRequestException("The speed server didn't answer."); }
    }

    private static async Task DownloadAsync(HttpClient client, int size, Action<int> count, CancellationToken cancellationToken)
    {
        using var response = await client.GetAsync($"{Server}/__down?bytes={size}", HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
        Check(response);
        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        var part = new byte[PartSize];
        for (var read = await stream.ReadAsync(part, cancellationToken).ConfigureAwait(false); read > 0; read = await stream.ReadAsync(part, cancellationToken).ConfigureAwait(false)) count(read);
    }

    private static async Task UploadAsync(HttpClient client, byte[] payload, int size, Action<int> count, CancellationToken cancellationToken)
    {
        using var content = new CountedContent(payload, size, count);
        using var response = await client.PostAsync($"{Server}/__up", content, cancellationToken).ConfigureAwait(false);
        Check(response);
    }

    private static void Check(HttpResponseMessage response)
    {
        if (response.StatusCode == HttpStatusCode.TooManyRequests)
        {
            // After a few tests in a row it can be a whole hour.
            var minutes = (int)System.Math.Ceiling((response.Headers.RetryAfter?.Delta ?? TimeSpan.Zero).TotalMinutes);
            throw new HttpRequestException($"The speed server asks for a pause. Try again {(minutes > 1 ? $"in {minutes} minutes" : "in a minute")}.", null, response.StatusCode);
        }
        if (!response.IsSuccessStatusCode) throw new HttpRequestException($"The speed server answered with HTTP {(int)response.StatusCode}.", null, response.StatusCode);
    }

    private static async Task<InternetSpeedDirection> MeasureSpeedAsync(Func<int, Action<int>, CancellationToken, Task> transfer, Func<CancellationToken, Task> ping, int[] sizes, long maxBytes, TimeSpan warmup, TimeSpan measured, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var over = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var gate = new Lock();
        var clock = Stopwatch.StartNew();
        var total = 0L;
        // Where the measurement begins. The line needs some time to reach its speed.
        var from = (Time: TimeSpan.Zero, Bytes: 0L);
        InternetSpeedDirection? result = null;
        Exception? failure = null;

        // Called while the gate is held.
        void Finish(bool early)
        {
            var now = clock.Elapsed;
            var (time, bytes) = now - from.Time >= TimeSpan.FromMilliseconds(500) ? from : default;
            result ??= new((total - bytes) * 8 / (now - time).TotalSeconds / 1e6, early, null);
        }

        void Count(int bytes)
        {
            lock (gate)
            {
                if (result is not null || over.IsCancellationRequested) return;
                total += bytes;
                // A fast line would use up its data within the warmup, so a third of it ends the warmup too.
                if (from.Bytes == 0 && total >= maxBytes / 3) from = (clock.Elapsed, total);
                if (total < maxBytes) return;
                Finish(early: true);
            }
            over.Cancel();
        }

        async Task WatchClockAsync()
        {
            try
            {
                await Task.Delay(warmup, over.Token).ConfigureAwait(false);
                lock (gate)
                {
                    if (from.Bytes == 0) from = (clock.Elapsed, total);
                }
                await Task.Delay(measured, over.Token).ConfigureAwait(false);
                lock (gate) Finish(early: false);
                over.Cancel();
            }
            catch (OperationCanceledException) { }
        }

        async Task ConnectAsync()
        {
            var step = 0;
            try
            {
                while (!over.IsCancellationRequested)
                {
                    var began = clock.Elapsed;
                    await transfer(sizes[step], Count, over.Token).ConfigureAwait(false);
                    if (clock.Elapsed - began < TimeSpan.FromSeconds(1)) step = System.Math.Min(step + 1, sizes.Length - 1);
                }
            }
            // The end of the measurement breaks off the requests that are still open. Anything else is a real fault.
            catch (Exception) when (over.IsCancellationRequested) { }
            catch (Exception exception)
            {
                Interlocked.CompareExchange(ref failure, exception, null);
                over.Cancel();
            }
        }

        var pings = new List<double>();
        async Task WatchLatencyAsync()
        {
            try
            {
                for (var wait = warmup; ; wait = TimeSpan.FromSeconds(1))
                {
                    await Task.Delay(wait, over.Token).ConfigureAwait(false);
                    var start = Stopwatch.GetTimestamp();
                    // One that fails is left out. The transfers say whether the connection is gone.
                    try { await ping(over.Token).ConfigureAwait(false); }
                    catch (HttpRequestException) { continue; }
                    pings.Add(Stopwatch.GetElapsedTime(start).TotalMilliseconds);
                }
            }
            catch (Exception) when (over.IsCancellationRequested) { }
        }

        await Task.WhenAll([WatchClockAsync(), WatchLatencyAsync(), .. Enumerable.Range(0, Connections).Select(_ => ConnectAsync())]).ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
        if (failure is not null) throw failure as HttpRequestException ?? new HttpRequestException("The connection to the speed server broke off.", failure);
        return result is { Mbps: > 0 } ? result with { LoadedLatency = pings.Count > 0 ? pings.Order().ElementAt(pings.Count / 2) : null } : throw new HttpRequestException("No data arrived from the speed server.");
    }

    private sealed class CountedContent : HttpContent
    {
        private readonly byte[] payload;
        private readonly int size;
        private readonly Action<int> count;

        public CountedContent(byte[] payload, int size, Action<int> count)
        {
            (this.payload, this.size, this.count) = (payload, size, count);
            Headers.ContentType = new("application/octet-stream");
        }

        protected override bool TryComputeLength(out long length)
        {
            length = size;
            return true;
        }

        protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context) => SerializeToStreamAsync(stream, context, CancellationToken.None);

        protected override async Task SerializeToStreamAsync(Stream stream, TransportContext? context, CancellationToken cancellationToken)
        {
            for (var sent = 0; sent < size;)
            {
                var start = sent % payload.Length;
                var length = System.Math.Min(PartSize, System.Math.Min(size - sent, payload.Length - start));
                await stream.WriteAsync(payload.AsMemory(start, length), cancellationToken).ConfigureAwait(false);
                sent += length;
                count(length);
            }
        }
    }
}
