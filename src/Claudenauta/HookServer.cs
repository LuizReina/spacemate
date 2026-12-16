using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json.Nodes;

namespace Claudenauta;

/// <summary>
/// Minimal HTTP/1.1 server on 127.0.0.1 that receives Claude Code `http` hooks.
/// Raw sockets instead of HttpListener: no URL ACL needed, and the client port is
/// available to look up the owning claude process while the connection is open.
/// </summary>
public sealed class HookServer(int port, Action<JsonObject, int?> onEvent)
{
    readonly TcpListener _listener = new(IPAddress.Loopback, port);

    public void Start()
    {
        _listener.Start();
        _ = Task.Run(AcceptLoop);
    }

    async Task AcceptLoop()
    {
        while (true)
        {
            var client = await _listener.AcceptTcpClientAsync();
            _ = Task.Run(() => Handle(client));
        }
    }

    async Task Handle(TcpClient client)
    {
        using var _ = client;
        try
        {
            var stream = client.GetStream();
            client.ReceiveTimeout = 3000;
            var body = await ReadBody(stream);
            int? pid = ProcessTools.TcpClientOwner(((IPEndPoint)client.Client.RemoteEndPoint!).Port, port);
            var resp = Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Length: 0\r\nConnection: close\r\n\r\n");
            await stream.WriteAsync(resp);
            if (body != null && JsonNode.Parse(body) is JsonObject obj) onEvent(obj, pid);
        }
        catch { /* a malformed request must never take the server down */ }
    }

    static async Task<string?> ReadBody(NetworkStream s)
    {
        var buf = new List<byte>();
        var one = new byte[1];
        // headers
        while (!(buf.Count >= 4 && buf[^4] == '\r' && buf[^3] == '\n' && buf[^2] == '\r' && buf[^1] == '\n'))
        {
            if (await s.ReadAsync(one) == 0 || buf.Count > 64 * 1024) return null;
            buf.Add(one[0]);
        }
        var headers = Encoding.ASCII.GetString(buf.ToArray()).Split("\r\n");
        int len = 0; bool chunked = false;
        foreach (var h in headers)
        {
            var i = h.IndexOf(':'); if (i < 0) continue;
            var name = h[..i].Trim(); var val = h[(i + 1)..].Trim();
            if (name.Equals("Content-Length", StringComparison.OrdinalIgnoreCase)) len = int.Parse(val);
            if (name.Equals("Transfer-Encoding", StringComparison.OrdinalIgnoreCase) && val.Contains("chunked", StringComparison.OrdinalIgnoreCase)) chunked = true;
        }
        if (!chunked) return Encoding.UTF8.GetString(await ReadExact(s, len));

        var body = new MemoryStream();
        while (true)
        {
            var sizeLine = await ReadLine(s);
            int size = Convert.ToInt32(sizeLine.Split(';')[0].Trim(), 16);
            if (size == 0) { await ReadLine(s); break; }
            body.Write(await ReadExact(s, size));
            await ReadLine(s);
        }
        return Encoding.UTF8.GetString(body.ToArray());
    }

    static async Task<byte[]> ReadExact(NetworkStream s, int n)
    {
        var b = new byte[n]; int read = 0;
        while (read < n) { int r = await s.ReadAsync(b.AsMemory(read)); if (r == 0) throw new EndOfStreamException(); read += r; }
        return b;
    }

    static async Task<string> ReadLine(NetworkStream s)
    {
        var sb = new StringBuilder(); var one = new byte[1];
        while (await s.ReadAsync(one) > 0) { if (one[0] == '\n') break; if (one[0] != '\r') sb.Append((char)one[0]); }
        return sb.ToString();
    }
}
