using System;
using System.Collections.Generic;

namespace Application.DTOs.Marketplace;

/// <summary>
/// Pazaryeri (marketplace) extension kodları. CompanyExtensionSettings kayıtları bu kodlar üzerinden çözümlenir.
/// </summary>
public static class MarketplaceProviders
{
    public const string Trendyol = "trendyol";
    public const string Ticimax = "ticimax";
    public const string Ikas = "ikas";
    public const string Hepsiburada = "hepsiburada";
    public const string MngCargo = "mngcargo";
    public const string HepsijetCargo = "hepsijetcargo";
    public const string YurticiCargo = "yurticicargo";
}

/// <summary>
/// CompanyExtensionSettings üzerinde tutulan pazaryeri ayar anahtarları.
/// </summary>
public static class MarketplaceSettingKeys
{
    public const string ApiKey = "api_key";
    public const string ApiSecret = "api_secret";
    public const string SellerId = "seller_id";
    public const string UserAgent = "user_agent";
    public const string SiteUrl = "siteurl";
    public const string WebServiceCode = "web_service_code";
    public const string StoreName = "store_name";
    public const string AuthorizedAppId = "authorized_app_id";
    public const string UserName = "username";
    public const string Password = "password";
    public const string CustomerNumber = "customer_number";
    public const string WsUrl = "ws_url";
}

/// <summary>
/// Bir şirketin tek bir pazaryeri için çözümlenmiş ayarları.
/// </summary>
public sealed record MarketplaceCredentials(string Provider, IReadOnlyDictionary<string, string> Values)
{
    /// <summary>
    /// Zorunlu ayarı döner, eksikse <see cref="InvalidOperationException"/> fırlatır.
    /// </summary>
    public string Require(string key)
    {
        if (!Values.TryGetValue(key, out var value) || string.IsNullOrWhiteSpace(value))
            throw new InvalidOperationException($"'{Provider}' entegrasyonu için '{key}' ayarı tanımlı değil.");

        return value;
    }

    /// <summary>
    /// Opsiyonel ayarı döner, yoksa null.
    /// </summary>
    public string? Get(string key)
        => Values.TryGetValue(key, out var value) && !string.IsNullOrWhiteSpace(value) ? value : null;
}

/// <summary>
/// Pazaryeri select (okuma) operasyonlarının standart sonucu.
/// </summary>
public sealed record MarketplaceToolResult(
    bool Success,
    string Provider,
    string ToolName,
    string? DataJson,
    int? RowCount,
    string? ErrorMessage)
{
    public static MarketplaceToolResult Ok(string provider, string toolName, string dataJson, int? rowCount = null)
        => new(true, provider, toolName, dataJson, rowCount, null);

    public static MarketplaceToolResult Fail(string provider, string toolName, string errorMessage)
        => new(false, provider, toolName, null, null, errorMessage);
}
