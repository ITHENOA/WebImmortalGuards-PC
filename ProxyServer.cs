using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;

internal sealed class ProxyServer : IDisposable
{
    private static readonly HttpClient Resolver = CreateResolver();
    private readonly TcpListener listener;
    private readonly CancellationTokenSource stopping = new();
    private readonly Task workers;

    public ProxyServer(int port)
    {
        listener = new TcpListener(IPAddress.Loopback, port);
        try
        {
            listener.Start();
        }
        catch
        {
            listener.Dispose();
            stopping.Dispose();
            throw;
        }

        workers = Task.Run(() => Task.WhenAll(Enumerable.Range(0, 64).Select(_ => ServeAsync())));
    }

    public void Dispose()
    {
        stopping.Cancel();
        listener.Stop();
        _ = workers.ContinueWith(_ => stopping.Dispose(), TaskScheduler.Default);
    }

    private async Task ServeAsync()
    {
        var token = stopping.Token;
        while (!token.IsCancellationRequested)
        {
            try
            {
                using var client = await listener.AcceptTcpClientAsync(token);
                await TunnelAsync(client.GetStream(), token);
            }
            catch (Exception error) when (error is IOException or SocketException or OperationCanceledException or InvalidOperationException)
            {
                if (token.IsCancellationRequested)
                    return;
            }
        }
    }

    private static HttpClient CreateResolver()
    {
        var client = new HttpClient(new SocketsHttpHandler { UseProxy = false, AllowAutoRedirect = false });
        client.DefaultRequestHeaders.Accept.ParseAdd("application/dns-json");
        return client;
    }

    private static async Task TunnelAsync(NetworkStream client, CancellationToken stopping)
    {
        using var handshake = CancellationTokenSource.CreateLinkedTokenSource(stopping);
        handshake.CancelAfter(TimeSpan.FromSeconds(15));
        var token = handshake.Token;
        var buffer = new byte[8192];
        var received = 0;
        var headerEnd = -1;
        while (headerEnd < 0 && received < buffer.Length)
        {
            var count = await client.ReadAsync(buffer.AsMemory(received), token);
            if (count == 0)
                return;

            var searchStart = Math.Max(0, received - 3);
            received += count;
            var position = buffer.AsSpan(searchStart, received - searchStart).IndexOf("\r\n\r\n"u8);
            if (position >= 0)
                headerEnd = searchStart + position + 4;
        }

        if (headerEnd < 0)
        {
            await ReplyAsync(client, "431 Request Header Fields Too Large", token);
            return;
        }

        var lineEnd = buffer.AsSpan(0, headerEnd).IndexOf("\r\n"u8);
        var parts = Encoding.ASCII.GetString(buffer, 0, lineEnd).Split(' ');
        if (parts.Length != 3 || parts[0] != "CONNECT" || !parts[1].EndsWith(":443", StringComparison.Ordinal))
        {
            await ReplyAsync(client, "405 Method Not Allowed", token);
            return;
        }

        var host = parts[1][..^4].Trim('[', ']');
        if (Uri.CheckHostName(host) == UriHostNameType.Unknown)
        {
            await ReplyAsync(client, "400 Bad Request", token);
            return;
        }

        using var backend = new TcpClient { NoDelay = true };
        try
        {
            var addresses = await ResolveAsync(host, token);
            await backend.ConnectAsync(addresses, 443, token);
        }
        catch (Exception error) when (error is HttpRequestException or JsonException or SocketException or IOException or OperationCanceledException)
        {
            stopping.ThrowIfCancellationRequested();
            await ReplyAsync(client, "502 Bad Gateway", CancellationToken.None);
            return;
        }

        await client.WriteAsync("HTTP/1.1 200 Connection Established\r\n\r\n"u8.ToArray(), token);
        using var server = backend.GetStream();
        handshake.CancelAfter(TimeSpan.FromSeconds(15));
        var initialData = buffer.AsMemory(headerEnd, received - headerEnd);
        if (initialData.IsEmpty)
            initialData = buffer.AsMemory(0, await client.ReadAsync(buffer, token));
        if (initialData.IsEmpty)
            return;

        await SendFirstFlightAsync(server, initialData, token);
        using var relay = CancellationTokenSource.CreateLinkedTokenSource(stopping);
        var upload = client.CopyToAsync(server, relay.Token);
        var download = server.CopyToAsync(client, relay.Token);
        await Task.WhenAny(upload, download);
        await relay.CancelAsync();
        try
        {
            await Task.WhenAll(upload, download);
        }
        catch (OperationCanceledException) when (relay.IsCancellationRequested)
        {
            // The other side closed the tunnel.
        }
    }

    private static async Task<IPAddress[]> ResolveAsync(string host, CancellationToken token)
    {
        if (IPAddress.TryParse(host, out var literal))
            return [literal];

        var query = $"name={Uri.EscapeDataString(host)}&type=A";
        JsonDocument answerJson;
        using (var primaryTimeout = CancellationTokenSource.CreateLinkedTokenSource(token))
        {
            primaryTimeout.CancelAfter(TimeSpan.FromSeconds(3));
            try
            {
                answerJson = await QueryDnsAsync($"https://8.8.8.8/resolve?{query}", primaryTimeout.Token);
            }
            catch (Exception error) when (error is HttpRequestException or JsonException or OperationCanceledException)
            {
                answerJson = await QueryDnsAsync($"https://1.1.1.1/dns-query?{query}", token);
            }
        }
        using var json = answerJson;
        var addresses = new List<IPAddress>();
        if (json.RootElement.TryGetProperty("Answer", out var answers) && answers.ValueKind == JsonValueKind.Array)
        {
            foreach (var answer in answers.EnumerateArray())
            {
                if (answer.TryGetProperty("type", out var type) && type.ValueKind == JsonValueKind.Number &&
                    type.TryGetInt32(out var recordType) && recordType == 1 &&
                    answer.TryGetProperty("data", out var data) && data.ValueKind == JsonValueKind.String &&
                    IPAddress.TryParse(data.GetString(), out var address) && address.AddressFamily == AddressFamily.InterNetwork)
                    addresses.Add(address);
            }
        }

        if (addresses.Count == 0)
            throw new IOException("DNS resolver returned no IPv4 addresses.");

        return [.. addresses];
    }

    private static async Task<JsonDocument> QueryDnsAsync(string uri, CancellationToken token)
    {
        using var response = await Resolver.GetAsync(uri, token);
        response.EnsureSuccessStatusCode();
        return JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync(token));
    }

    private static async Task SendFirstFlightAsync(NetworkStream server, ReadOnlyMemory<byte> data, CancellationToken token)
    {
        var segmentSize = Math.Max(1, (data.Length + 7) / 8);
        while (data.Length > segmentSize)
        {
            await server.WriteAsync(data[..segmentSize], token);
            data = data[segmentSize..];
            await Task.Delay(1, token);
        }
        await server.WriteAsync(data, token);
    }

    private static Task ReplyAsync(NetworkStream client, string status, CancellationToken token) =>
        client.WriteAsync(Encoding.ASCII.GetBytes($"HTTP/1.1 {status}\r\nConnection: close\r\nContent-Length: 0\r\n\r\n"), token).AsTask();
}
