using System;
using System.Collections.Generic;

namespace Application.DTOs.Marketplace;

/// <summary>
/// Pazaryeri (marketplace) extension kodları. CompanyExtensionSettings kayıtları bu kodlar üzerinden çözümlenir.
/// </summary>
public static class MarketplaceProviders
{
    public const string Trendyol = "trendyol";
    public const string Beymen = "beymen";
    public const string Boyner = "boyner";
    public const string Shopify = "shopify";
    public const string Ticimax = "ticimax";
    public const string Ideasoft = "ideasoft";
    public const string Ikas = "ikas";
    public const string Hepsiburada = "hepsiburada";
    public const string MngCargo = "mngcargo";
    public const string HepsijetCargo = "hepsijetcargo";
    public const string YurticiCargo = "yurticicargo";
    public const string ArasCargo = "arascargo";
    public const string SuratCargo = "suratcargo";
}

/// <summary>
/// CompanyExtensionSettings üzerinde tutulan pazaryeri ayar anahtarları.
/// </summary>
public static class MarketplaceSettingKeys
{
    public const string ApiKey = "api_key";
    public const string ApiSecret = "api_secret";
    public const string ClientId = "client_id";
    public const string ClientSecret = "client_secret";
    public const string SellerId = "seller_id";
    public const string UserAgent = "user_agent";
    public const string BaseUrl = "base_url";
    public const string SiteUrl = "siteurl";
    public const string WebServiceCode = "web_service_code";
    public const string StoreName = "store_name";
    public const string AuthorizedAppId = "authorized_app_id";
    public const string Shop = "shop";
    public const string AccessToken = "access_token";
    public const string ApiVersion = "api_version";
    public const string UserName = "user_name";
    public const string LegacyUserName = "username";
    public const string Password = "password";
    public const string CustomerNumber = "customer_number";
    public const string CustomerCode = "customer_code";
    public const string WsUrl = "ws_url";

    public const string ApiKeyAo = "api_key_ao";
    public const string ApiKeyGo = "api_key_go";
    public const string ApiSecretAo = "api_secret_ao";
    public const string ApiSecretGo = "api_secret_go";
    public const string CustomerCodeAo = "customer_code_ao";
    public const string CustomerCodeGo = "customer_code_go";
    public const string PasswordAo = "password_ao";
    public const string PasswordGo = "password_go";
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

    public string RequireAny(params string[] keys)
    {
        ArgumentNullException.ThrowIfNull(keys);

        foreach (var key in keys)
        {
            if (string.IsNullOrWhiteSpace(key))
                continue;

            var value = Get(key);
            if (!string.IsNullOrWhiteSpace(value))
                return value;
        }

        throw new InvalidOperationException($"'{Provider}' entegrasyonu için anahtarlardan en az biri tanımlı olmalı: {string.Join(", ", keys)}");
    }

    public string? GetAny(params string[] keys)
    {
        ArgumentNullException.ThrowIfNull(keys);

        foreach (var key in keys)
        {
            if (string.IsNullOrWhiteSpace(key))
                continue;

            var value = Get(key);
            if (!string.IsNullOrWhiteSpace(value))
                return value;
        }

        return null;
    }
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
