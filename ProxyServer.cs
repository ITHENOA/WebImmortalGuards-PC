using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Runtime.InteropServices;

internal sealed class ProxyServer : IDisposable
{
    private readonly MobileDns resolver;
    private readonly SemaphoreSlim lookupSlots = new(32);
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

        resolver = new MobileDns(port);
        workers = Task.Run(() => Task.WhenAll(Enumerable.Range(0, 64).Select(_ => ServeAsync())));
    }

    public void Dispose()
    {
        stopping.Cancel();
        listener.Stop();
        _ = workers.ContinueWith(_ =>
        {
            resolver.Dispose();
            lookupSlots.Dispose();
            stopping.Dispose();
        }, TaskScheduler.Default);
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

    private async Task TunnelAsync(NetworkStream client, CancellationToken stopping)
    {
        using var handshake = CancellationTokenSource.CreateLinkedTokenSource(stopping);
        handshake.CancelAfter(TimeSpan.FromSeconds(21));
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

        var needsLookup = !IPAddress.TryParse(host, out _) &&
            !host.TrimEnd('.').Equals(MobileDns.Host, StringComparison.OrdinalIgnoreCase);
        if (needsLookup && !lookupSlots.Wait(0))
        {
            await ReplyAsync(client, "503 Service Unavailable", token);
            return;
        }

        using var backend = new TcpClient { NoDelay = true };
        var proxyError = "dns_error";
        var shortFlight = false;
        try
        {
            var route = await resolver.ResolveAsync(host, token);
            shortFlight = route.Direct;
            proxyError = "destination_unreachable";
            await backend.ConnectAsync(route.Address, 443, token);
        }
        catch (Exception error) when (error is HttpRequestException or SocketException or IOException or OperationCanceledException)
        {
            stopping.ThrowIfCancellationRequested();
            await ReplyAsync(client, "502 Bad Gateway", CancellationToken.None, proxyError);
            return;
        }
        finally
        {
            if (needsLookup)
                lookupSlots.Release();
        }

        await client.WriteAsync("HTTP/1.1 200 Connection Established\r\n\r\n"u8.ToArray(), token);
        using var server = backend.GetStream();
        handshake.CancelAfter(TimeSpan.FromSeconds(21));
        var initialData = buffer.AsMemory(headerEnd, received - headerEnd);
        await Task.Delay(100, token);
        if (initialData.IsEmpty)
            initialData = buffer.AsMemory(0, await client.ReadAsync(buffer, token));
        if (initialData.IsEmpty)
            return;

        await SendFirstFlightAsync(server, initialData, shortFlight, token);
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

    private static async Task SendFirstFlightAsync(NetworkStream server, ReadOnlyMemory<byte> data, bool shortFlight, CancellationToken token)
    {
        if (shortFlight)
        {
            var size = Math.Max(1, (data.Length + 7) / 8);
            while (data.Length > size)
            {
                await server.WriteAsync(data[..size], token);
                data = data[size..];
                await Task.Delay(1, token);
            }
            await server.WriteAsync(data, token);
            return;
        }

        var count = Math.Min(299, Math.Max(0, data.Length - 2));
        var candidates = Enumerable.Range(1, Math.Max(0, data.Length - 2)).ToArray();
        Random.Shared.Shuffle(candidates.AsSpan());
        Array.Sort(candidates, 0, count);

        // Windows otherwise rounds the Android app's 1 ms interval to the default timer tick.
        var preciseTimer = timeBeginPeriod(1) == 0;
        try
        {
            var start = 0;
            for (var index = 0; index < count; index++)
            {
                var boundary = candidates[index];
                await server.WriteAsync(data[start..boundary], token);
                start = boundary;
                await Task.Delay(1, token);
            }
            await server.WriteAsync(data[start..], token);
        }
        finally
        {
            if (preciseTimer)
                timeEndPeriod(1);
        }
    }

    [DllImport("winmm.dll")]
    private static extern uint timeBeginPeriod(uint period);

    [DllImport("winmm.dll")]
    private static extern uint timeEndPeriod(uint period);

    private static Task ReplyAsync(NetworkStream client, string status, CancellationToken token, string? proxyError = null) =>
        client.WriteAsync(Encoding.ASCII.GetBytes($"HTTP/1.1 {status}\r\n{(proxyError is null ? "" : $"Proxy-Status: Immortal-PC; error={proxyError}\r\n")}Connection: close\r\nContent-Length: 0\r\n\r\n"), token).AsTask();
}
