using System.Diagnostics;
using System.Net;
using KillerTools.Engine.Network;

/// <summary>Runs the speed test over a line whose speed is known. Nothing leaves this computer.</summary>
internal static class InternetSpeedTestChecks
{
    private static readonly TimeSpan Warmup = TimeSpan.FromMilliseconds(600), Measured = TimeSpan.FromMilliseconds(1200);

    public static void Run() => RunAsync().GetAwaiter().GetResult();

    private static async Task RunAsync()
    {
        // The first 500 ms are slow, and the warmup keeps them out of the result.
        var line = new Line(downloadMbps: 80, uploadMbps: 40, slowStart: TimeSpan.FromMilliseconds(500));
        var result = await Measure(line);
        Between(70, 90, result.Download.Mbps, "download");
        Between(33, 47, result.Upload.Mbps, "upload");
        True(!result.Download.EndedEarly && !result.Upload.EndedEarly, "A full measurement doesn't end early.");
        True(result.Latency is >= 0 and < 100 && result.Jitter is >= 0 and < 100, "Latency and jitter are in milliseconds.");
        // This line answers 60 ms later while it is busy, and that is what slow video calls during a download are about.
        True(result.Download.LoadedLatency is >= 55 and < 200 && result.Upload.LoadedLatency is >= 55 and < 200 && result.Latency < 50, $"The latency under load is measured: {result}");
        True(result.Server == "https://speed.cloudflare.com", "The result names its server.");
        True(line.MostOpen == 2,$"Two connections at once, not {line.MostOpen}.");
        True(line.Asked.All(address => address.StartsWith("https://speed.cloudflare.com/__", StringComparison.Ordinal)), "Only the speed server is asked.");
        // One that opens the connection and five that count, before any data.
        True(line.Asked.Take(6).All(address => address.EndsWith("/__down?bytes=0", StringComparison.Ordinal)) && !line.Asked[6].EndsWith("bytes=0", StringComparison.Ordinal), "Six pings come first.");

        // A fast line reaches the data limit before the warmup is over, and its slow start still stays out of the result.
        using (var client = new HttpClient(new Line(800, 800, TimeSpan.FromMilliseconds(300)))) result = await InternetSpeedTest.RunAsync(client, TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(5), default);
        Between(700, 900, result.Download.Mbps, "fast download");
        True(result.Download.EndedEarly && result.Upload.EndedEarly, "The data limit ended it.");

        // Requests grow on a fast line. The server asks for an hour's pause after about 350 MB, so a whole test stays well below that.
        var fast = new Line(double.PositiveInfinity, double.PositiveInfinity, TimeSpan.Zero);
        result = await Measure(fast);
        True(result.Download.EndedEarly && result.Upload.EndedEarly && result.Download.Mbps > 0 && result.Upload.Mbps > 0, "The data limit ends a direction early.");
        // The server refuses some other sizes, such as 16 MB, from anything that isn't a web page.
        True(fast.Downloads.Distinct().Order().SequenceEqual([1_000_000, 10_000_000, 25_000_000]), "Downloads grow to 25 MB: " + string.Join(", ", fast.Downloads.Distinct().Order()));
        True(fast.Uploads.Distinct().Order().SequenceEqual([1_000_000, 10_000_000]), "Uploads grow to 10 MB: " + string.Join(", ", fast.Uploads.Distinct().Order()));
        True(fast.Downloads.Sum() + fast.Uploads.Sum() < 280_000_000, $"A whole test asks for {fast.Downloads.Sum() / 1e6} and {fast.Uploads.Sum() / 1e6} MB.");

        // A server that asks for a pause gets one. Nothing is tried again.
        var busy = new Line(80, 80, TimeSpan.Zero) { Status = HttpStatusCode.TooManyRequests };
        var pause = await Fails<HttpRequestException>(() => Measure(busy));
        True(pause.StatusCode == HttpStatusCode.TooManyRequests && pause.Message.Contains("Try again in 60 minutes.", StringComparison.Ordinal) && busy.Asked.Count == 1, "HTTP 429 ends the test at once and says how long to wait: " + pause.Message);

        // A broken transfer fails quickly and doesn't become a low speed.
        var clock = Stopwatch.StartNew();
        await Fails<HttpRequestException>(() => Measure(new Line(80, 80, TimeSpan.Zero) { TransferStatus = HttpStatusCode.BadGateway }));
        True(clock.Elapsed < TimeSpan.FromSeconds(3), "A failed transfer doesn't wait for the clock.");
        await Fails<HttpRequestException>(() => Measure(new Line(0, 80, TimeSpan.Zero)));

        using var stop = new CancellationTokenSource(TimeSpan.FromMilliseconds(1700));
        clock.Restart();
        await Fails<OperationCanceledException>(() => Measure(new Line(80, 80, TimeSpan.Zero), stop.Token));
        True(clock.Elapsed < TimeSpan.FromSeconds(3), "Stopping ends it at once.");
    }

    private static async Task<InternetSpeedResult> Measure(Line line, CancellationToken cancellationToken = default)
    {
        using var client = new HttpClient(line);
        return await InternetSpeedTest.RunAsync(client, Warmup, Measured, cancellationToken);
    }

    private static void Between(double low, double high, double value, string what) => True(value >= low && value <= high, $"The {what} speed is {value:0.0} Mbps, not {low} to {high}.");
    private static void True(bool value, string message)
    {
        if (!value) throw new InvalidOperationException(message);
    }
    private static async Task<T> Fails<T>(Func<Task> action) where T : Exception
    {
        try { await action(); }
        catch (T exception) { return exception; }
        throw new InvalidOperationException($"Expected {typeof(T).Name}.");
    }

    private sealed class Line(double downloadMbps, double uploadMbps, TimeSpan slowStart) : HttpMessageHandler
    {
        private readonly Lock gate = new();
        private readonly Stopwatch clock = new();
        private double busyUntil;
        // By direction, because the end of the download cuts off what is still open.
        private readonly int[] open = new int[2];
        public HttpStatusCode Status { get; init; } = HttpStatusCode.OK;
        public HttpStatusCode TransferStatus { get; init; } = HttpStatusCode.OK;
        public List<string> Asked { get; } = [];
        public List<long> Downloads { get; } = [];
        public List<long> Uploads { get; } = [];
        public int MostOpen { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var address = request.RequestUri!.AbsoluteUri;
            var upload = request.Method == HttpMethod.Post;
            var size = upload ? request.Content!.Headers.ContentLength!.Value : long.Parse(address[(address.IndexOf('=') + 1)..]);
            var transfer = upload || size > 0;
            lock (gate)
            {
                Asked.Add(address);
                if (transfer)
                {
                    (upload ? Uploads : Downloads).Add(size);
                    MostOpen = Math.Max(MostOpen, ++open[upload ? 1 : 0]);
                    clock.Start();
                }
            }
            if (!transfer)
            {
                if (clock.IsRunning) await Task.Delay(60, cancellationToken);
                var answer = new HttpResponseMessage(Status) { Content = new ByteArrayContent([]) };
                if (Status == HttpStatusCode.TooManyRequests) answer.Headers.RetryAfter = new(TimeSpan.FromSeconds(3581));
                return answer;
            }
            if (TransferStatus != HttpStatusCode.OK) return new(TransferStatus);
            if (!upload) return new(HttpStatusCode.OK) { Content = new StreamContent(new Throttled(this, downloadMbps, size)) };
            await request.Content!.CopyToAsync(new Throttled(this, uploadMbps, size), cancellationToken);
            Close(1);
            return new(HttpStatusCode.OK);
        }

        private void Close(int direction)
        {
            lock (gate) open[direction]--;
        }

        // The connections share one line, so each part waits until the line has carried everything before it.
        private async Task Carry(int bytes, double mbps, CancellationToken cancellationToken)
        {
            if (double.IsPositiveInfinity(mbps)) return;
            if (mbps == 0) await Task.Delay(Timeout.Infinite, cancellationToken);
            double wait;
            lock (gate)
            {
                var now = clock.Elapsed.TotalSeconds;
                var rate = (clock.Elapsed < slowStart ? mbps / 10 : mbps) * 1e6 / 8;
                // 50 ms of buffer, as on a real line, or every late timer would make it slower than it says.
                busyUntil = Math.Max(now - 0.05, busyUntil) + bytes / rate;
                wait = busyUntil - now;
            }
            if (wait > 0.001) await Task.Delay(TimeSpan.FromSeconds(wait), cancellationToken);
        }

        private sealed class Throttled(Line line, double mbps, long size) : Stream
        {
            private long left = size;
            public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
            {
                var count = (int)Math.Min(buffer.Length, left);
                if (count == 0) return 0;
                await line.Carry(count, mbps, cancellationToken);
                left -= count;
                if (left == 0) line.Close(0);
                return count;
            }
            public override async ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default) => await line.Carry(buffer.Length, mbps, cancellationToken);
            public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) => WriteAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();
            public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
            public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
            public override void Flush() { }
            public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
            public override void SetLength(long value) => throw new NotSupportedException();
            public override bool CanRead => true;
            public override bool CanSeek => false;
            public override bool CanWrite => true;
            public override long Length => throw new NotSupportedException();
            public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        }
    }
}
