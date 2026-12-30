/// <summary>Stands in for the speed server with a line that is never the limit, and writes down what it was asked for.</summary>
internal sealed class EndlessLine : HttpMessageHandler
{
    private readonly Lock gate = new();
    public SortedSet<string> Servers { get; } = [];
    public SortedSet<long> Downloads { get; } = [];
    public SortedSet<long> Uploads { get; } = [];
    public int Pings { get; private set; }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var address = request.RequestUri!;
        var upload = request.Method == HttpMethod.Post;
        var size = upload ? request.Content!.Headers.ContentLength!.Value : long.Parse(address.Query["?bytes=".Length..]);
        lock (gate)
        {
            Servers.Add(address.GetLeftPart(UriPartial.Authority));
            if (size == 0) Pings++;
            else (upload ? Uploads : Downloads).Add(size);
        }
        if (upload) await request.Content!.CopyToAsync(Stream.Null, cancellationToken);
        return new(System.Net.HttpStatusCode.OK) { Content = new ByteArrayContent(upload ? [] : new byte[size]) };
    }
}
