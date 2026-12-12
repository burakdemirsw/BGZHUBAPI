using System.Net;
using System.Net.Sockets;

namespace Api.Common;

/// <summary>
/// İsteği atan istemcinin IP'si ve yerel ağ kontrolü.
/// </summary>
// API, X-Forwarded-For'u her kaynaktan kabul eder (Program.cs, iç ağdaki proxy için KnownProxies boş). Bağlantı doğrudan
// dışarıdan geliyorsa bu başlığı istemci kendisi yazmıştır: başkasının IP'sini yazıp onu engelletebilir. Bu yüzden
// başlıktan okunan adrese yalnız bağlantı iç ağdan (proxy'den) geldiyse güvenilir; bağlantının asıl adresi
// UseForwardedHeaders'tan önce CaptureConnectionIp ile saklanır.
public static class ClientIp
{
    private const string ConnectionIpKey = "ClientIp.ConnectionIp";

    /// <summary>
    /// İstemcinin IP'si (IPv4'e eşlenmiş IPv6 adresi IPv4'e çevrilir).
    /// </summary>
    public static IPAddress? Get(HttpContext context)
    {
        IPAddress? forwardedIp = Normalize(context.Connection.RemoteIpAddress);
        if (context.Items[ConnectionIpKey] is not IPAddress connectionIp)
            return forwardedIp;

        connectionIp = Normalize(connectionIp)!;
        return IsLocalNetwork(connectionIp) ? forwardedIp : connectionIp;
    }

    /// <summary>
    /// Yerel / özel ağ adresi mi (loopback, 10.x, 172.16-31.x, 192.168.x, 100.64-127.x, link-local, IPv6 ULA).
    /// </summary>
    // API bir proxy ya da VPN arkasındaysa istekler bu adreslerden gelebilir; böyle bir adres engellenirse API herkese
    // kapanır. Bu yüzden bu adresler yayın uçlarından reddedilir ama engellenmez.
    public static bool IsLocalNetwork(IPAddress ip)
    {
        ip = Normalize(ip)!;
        if (IPAddress.IsLoopback(ip))
            return true;
        if (ip.AddressFamily == AddressFamily.InterNetworkV6)
            return ip.IsIPv6LinkLocal || ip.IsIPv6SiteLocal || ip.IsIPv6UniqueLocal;

        byte[] b = ip.GetAddressBytes();
        return b[0] == 10
            || (b[0] == 172 && b[1] >= 16 && b[1] <= 31)
            || (b[0] == 192 && b[1] == 168)
            || (b[0] == 169 && b[1] == 254)
            || (b[0] == 100 && b[1] >= 64 && b[1] <= 127);
    }

    /// <summary>
    /// Bağlantının asıl adresini saklar; UseForwardedHeaders'tan önce çağrılmalıdır.
    /// </summary>
    public static IApplicationBuilder CaptureConnectionIp(this IApplicationBuilder app)
    {
        return app.Use((context, next) =>
        {
            if (context.Connection.RemoteIpAddress is not null)
                context.Items[ConnectionIpKey] = context.Connection.RemoteIpAddress;
            return next(context);
        });
    }

    private static IPAddress? Normalize(IPAddress? ip) =>
        ip is not null && ip.IsIPv4MappedToIPv6 ? ip.MapToIPv4() : ip;
}
