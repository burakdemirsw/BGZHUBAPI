using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;

namespace Storefront.Persistance.Concretes.Services.Common;

/// <summary>
/// Adresi mesajdan gelen isteklerin bağlantısı: yalnız internetteki adreslere bağlanır. Denetim ad çözüldükten sonra,
/// bağlanılan IP üzerinde yapılır; böylece iç ağa çözülen alan adı ve iç ağa yönlendiren sayfa da engellenir.
/// </summary>
internal static class StorefrontPublicHttpHandler
{
    private static readonly int[] AllowedPorts = [80, 443];
    private const int MaxRedirects = 3;

    public static SocketsHttpHandler Create() => new()
    {
        AllowAutoRedirect = true,
        MaxAutomaticRedirections = MaxRedirects,
        AutomaticDecompression = DecompressionMethods.All,
        UseCookies = false,
        UseProxy = false,
        ConnectTimeout = TimeSpan.FromSeconds(3),
        ConnectCallback = ConnectAsync,
    };

    private static async ValueTask<Stream> ConnectAsync(SocketsHttpConnectionContext context, CancellationToken cancellationToken)
    {
        var endPoint = context.DnsEndPoint;
        if (!AllowedPorts.Contains(endPoint.Port))
            throw new HttpRequestException($"İzin verilmeyen port: {endPoint.Port}");

        var addresses = (await Dns.GetHostAddressesAsync(endPoint.Host, cancellationToken)).Where(IsPublic).ToArray();
        if (addresses.Length == 0)
            throw new HttpRequestException("Adres internette değil.");

        var socket = new Socket(SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
        try
        {
            await socket.ConnectAsync(addresses, endPoint.Port, cancellationToken);
            return new NetworkStream(socket, ownsSocket: true);
        }
        catch
        {
            socket.Dispose();
            throw;
        }
    }

    /// <summary>Adres internette mi: yerel, özel, bağlantı yerel, paylaşılan, çoklu yayın ve ayrılmış aralıklar kabul edilmez.</summary>
    public static bool IsPublic(IPAddress address)
    {
        if (address.IsIPv4MappedToIPv6)
            address = address.MapToIPv4();
        if (IPAddress.IsLoopback(address))
            return false;

        if (address.AddressFamily == AddressFamily.InterNetwork)
        {
            var b = address.GetAddressBytes();
            return b[0] switch
            {
                0 or 10 or 127 or >= 224 => false,
                100 when b[1] is >= 64 and <= 127 => false,
                169 when b[1] == 254 => false,
                172 when b[1] is >= 16 and <= 31 => false,
                192 when b[1] == 168 || (b[1] == 0 && b[2] is 0 or 2) => false,
                198 when b[1] is 18 or 19 || (b[1] == 51 && b[2] == 100) => false,
                203 when b[1] == 0 && b[2] == 113 => false,
                _ => true,
            };
        }

        // IPv6'da yalnız genel yayın aralığı (2000::/3); 6to4 ve NAT64 iç IPv4 adresi taşıyabildiği için dışarıda bırakılır
        var v6 = address.GetAddressBytes();
        return (v6[0] & 0xE0) == 0x20 && !(v6[0] == 0x20 && v6[1] == 0x02);
    }
}
