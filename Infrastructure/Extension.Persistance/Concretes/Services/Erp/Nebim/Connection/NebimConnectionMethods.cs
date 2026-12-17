using Extension.Application.DTOs.Marketplace;

namespace Extension.Persistance.Concretes.Services.Erp.Nebim.Connection;

/// <summary>
/// Şirketin Nebim'e bağlanma yolu. Eklenti ayarı <c>use_sql_connection</c> ("SQL bağlantısını kullan") açıksa doğrudan SQL Server,
/// kapalıysa ya da hiç kaydedilmediyse Integrator kullanılır; yol kendiliğinden değişmez.
/// </summary>
public static class NebimConnectionMethods
{
    /// <summary>Açık / kapalı ayar; değeri <c>true</c> ya da <c>false</c>, varsayılanı kapalı.</summary>
    public const string UseSqlSettingKey = "use_sql_connection";

    public const string Integrator = "integrator";

    /// <summary>Integrator'ı olmayan müşteride doğrudan Nebim veritabanı.</summary>
    public const string Sql = "sql";

    internal static string Resolve(MarketplaceCredentials credentials)
        => bool.TryParse(credentials.Get(UseSqlSettingKey), out var useSql) && useSql ? Sql : Integrator;
}
