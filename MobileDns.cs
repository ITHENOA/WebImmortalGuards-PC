using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Globalization;
using System.Net;
using System.Text;

internal sealed class MobileDns(int proxyPort) : IDisposable
{
    internal const string Host = "sky.rethinkdns.com";
    internal static readonly IPAddress Bootstrap = IPAddress.Parse("172.67.162.27");

    private readonly ConcurrentDictionary<string, (IPAddress Address, long Expires)> cache =
        new(StringComparer.OrdinalIgnoreCase);
    private readonly HttpClient client = new(new SocketsHttpHandler
    {
        Proxy = new WebProxy($"http://127.0.0.1:{proxyPort}"),
        AllowAutoRedirect = false,
    });

    internal async Task<IPAddress> ResolveAsync(string host, CancellationToken token)
    {
        if (IPAddress.TryParse(host, out var address))
            return address;
        if (host.TrimEnd('.').Equals(Host, StringComparison.OrdinalIgnoreCase))
            return Bootstrap;
        if (cache.TryGetValue(host, out var cached) && cached.Expires > Environment.TickCount64)
            return cached.Address;

        var query = BuildQuery(host);
        var encoded = Convert.ToBase64String(query).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        using var request = new HttpRequestMessage(HttpMethod.Get,
            $"https://{Host}/?dns={encoded}&type=A&ct=application%2Fdns-message");
        request.Headers.Accept.ParseAdd("application/dns-message");
        using var response = await client.SendAsync(request, token);
        response.EnsureSuccessStatusCode();
        if (response.Content.Headers.ContentType?.MediaType != "application/dns-message")
            throw new IOException("Unexpected RethinkDNS response type.");

        var responseBytes = await response.Content.ReadAsByteArrayAsync(token);
        var answer = ReadAnswer(responseBytes, BinaryPrimitives.ReadUInt16BigEndian(query));
        if (cache.Count >= 1024)
            cache.Clear();
        cache[host] = (answer.Address, Environment.TickCount64 + answer.Ttl * 1000L);
        return answer.Address;
    }

    private static byte[] BuildQuery(string host)
    {
        var query = new List<byte>(64);
        var id = Random.Shared.Next(65536);
        query.AddRange([(byte)(id >> 8), (byte)id, 1, 0, 0, 1, 0, 0, 0, 0, 0, 0]);
        string ascii;
        try
        {
            ascii = new IdnMapping().GetAscii(host.TrimEnd('.'));
        }
        catch (ArgumentException error)
        {
            throw new IOException("Invalid DNS name.", error);
        }

        foreach (var label in ascii.Split('.'))
        {
            if (label.Length is < 1 or > 63 || query.Count + label.Length + 1 > 266)
                throw new IOException("Invalid DNS label length.");
            query.Add((byte)label.Length);
            query.AddRange(Encoding.ASCII.GetBytes(label));
        }
        query.AddRange([0, 0, 1, 0, 1]);
        return [.. query];
    }

    private static (IPAddress Address, uint Ttl) ReadAnswer(ReadOnlySpan<byte> message, ushort queryId)
    {
        if (message.Length < 12 || ReadUInt16(message, 0) != queryId ||
            (ReadUInt16(message, 2) & 0x820f) != 0x8000 || ReadUInt16(message, 4) != 1)
            throw new IOException("Invalid DNS response.");

        var position = SkipName(message, 12) + 4;
        var count = ReadUInt16(message, 6);
        for (var index = 0; index < count; index++)
        {
            position = SkipName(message, position);
            if (message.Length - position < 10)
                throw new IOException("Truncated DNS record.");
            var type = ReadUInt16(message, position);
            var recordClass = ReadUInt16(message, position + 2);
            var ttl = BinaryPrimitives.ReadUInt32BigEndian(message[(position + 4)..]);
            var length = ReadUInt16(message, position + 8);
            position += 10;
            if (message.Length - position < length)
                throw new IOException("Truncated DNS address.");
            if (type == 1 && recordClass == 1 && length == 4)
                return (new IPAddress(message.Slice(position, length)), ttl);
            position += length;
        }
        throw new IOException("RethinkDNS returned no IPv4 address.");
    }

    private static ushort ReadUInt16(ReadOnlySpan<byte> message, int position) =>
        BinaryPrimitives.ReadUInt16BigEndian(message[position..]);

    private static int SkipName(ReadOnlySpan<byte> message, int position)
    {
        while (position < message.Length)
        {
            var length = message[position++];
            if (length == 0)
                return position;
            if ((length & 0xc0) == 0xc0 && position < message.Length)
                return position + 1;
            if (length > 63)
                break;
            position += length;
        }
        throw new IOException("Invalid DNS record name.");
    }

    public void Dispose() => client.Dispose();
}
