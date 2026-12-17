using System.Text.RegularExpressions;
using Domain.Exceptions;
using Extension.Application.DTOs.Marketplace;
using Microsoft.Data.SqlClient;

namespace Extension.Persistance.Concretes.Services.Erp.Nebim.Connection;

/// <summary>Eklenti ayarlarından Nebim veritabanının bağlantı cümlesini kurar.</summary>
internal static partial class NebimSqlConnectionSettings
{
    private const string ServerKey = "sql_server";
    private const string DatabaseNameKey = "databaseName";
    private const string UserNameKey = "sql_username";
    private const string PasswordKey = "sql_password";

    private const string ApplicationName = "BGZHUB";
    private const int ConnectTimeoutSeconds = 15;

    /// <summary>Müşterinin canlı sunucusuna aynı anda açılan en fazla bağlantı.</summary>
    private const int MaxConnections = 10;

    internal static string BuildConnectionString(MarketplaceCredentials credentials)
        => new SqlConnectionStringBuilder
        {
            DataSource = ParseServer(credentials.Require(ServerKey)),
            InitialCatalog = credentials.Require(DatabaseNameKey),
            UserID = credentials.Require(UserNameKey),
            Password = credentials.Require(PasswordKey),
            ApplicationName = ApplicationName,
            ConnectTimeout = ConnectTimeoutSeconds,
            MaxPoolSize = MaxConnections,
            // Müşterinin SQL Server'ı kendi ürettiği sertifikayı kullanır: trafik şifrelenir, sertifikayı veren doğrulanamaz
            Encrypt = SqlConnectionEncryptOption.Mandatory,
            TrustServerCertificate = true
        }.ConnectionString;

    /// <summary>
    /// "sunucu", "sunucu,port", "sunucu:port" ve "sunucu\örnek" yazımlarını kabul eder. Yalnız TCP kullanılır; port yazıldıysa
    /// örnek adına gerek kalmaz.
    /// </summary>
    internal static string ParseServer(string server)
    {
        var match = ServerAddress().Match(server.Trim());
        if (!match.Success)
            throw AppErrors.NebimSqlConnectionFailed("SQL sunucu adresi geçerli değil. Örnek: 85.10.20.30,1433 ya da sunucu.firma.com,1433");

        var host = match.Groups["host"].Value;
        var port = match.Groups["port"];
        return port.Success ? $"tcp:{host},{port.Value}" : $"tcp:{host}{match.Groups["instance"].Value}";
    }

    [GeneratedRegex(@"^(?:tcp:)?(?<host>[A-Za-z0-9._-]+)(?<instance>\\[A-Za-z0-9_$#-]+)?(?:\s*[,:]\s*(?<port>\d{1,5}))?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ServerAddress();
}
