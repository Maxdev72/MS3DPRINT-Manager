using System.Net;
using System.Net.Sockets;

namespace MS3DPRINT.Manager.Companion.Services;

/// <summary>
/// HTTP for the phone: .NET's stack, because Android's own (HttpURLConnection) refuses WebDAV methods such as PROPFIND,
/// but with addresses looked up by Android, because .NET's own lookup fails on some phones (private DNS) where Android's works.
/// Certificates are still checked against Android's trust store.
/// </summary>
public static class AndroidNetwork
{
    public static HttpMessageHandler Handler() => new SocketsHttpHandler
    {
        AllowAutoRedirect = false,
        UseCookies = false,
        ConnectTimeout = TimeSpan.FromSeconds(20),
        ConnectCallback = ConnectAsync
    };

    private static async ValueTask<Stream> ConnectAsync(SocketsHttpConnectionContext context, CancellationToken token)
    {
        var host = context.DnsEndPoint.Host;
        Java.Net.InetAddress[] addresses;
        try { addresses = await Task.Run(() => Java.Net.InetAddress.GetAllByName(host)!, token); }
        catch (Java.Net.UnknownHostException exception)
        { throw new SocketException((int)SocketError.HostNotFound, host + " : " + exception.Message); }
        SocketException? last = null;
        foreach (var address in addresses)
        {
            if (address.GetAddress() is not { } bytes) continue;
            var socket = new Socket(SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
            try
            {
                await socket.ConnectAsync(new IPAddress(bytes), context.DnsEndPoint.Port, token);
                return new NetworkStream(socket, ownsSocket: true);
            }
            catch (SocketException exception) { socket.Dispose(); last = exception; }
            catch { socket.Dispose(); throw; }
        }
        throw last ?? new SocketException((int)SocketError.HostNotFound, host);
    }
}
