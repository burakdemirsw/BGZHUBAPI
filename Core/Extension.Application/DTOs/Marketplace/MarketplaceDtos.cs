using System;
using System.Collections.Generic;

namespace Extension.Application.DTOs.Marketplace;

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
    /// <summary>
    /// Sağlayıcının bildirdiği toplam kayıt sayısı (<see cref="RowCount"/> yalnız dönen sayfayı sayar); bildirmiyorsa null.
    /// </summary>
    public int? TotalCount { get; init; }

    /// <summary>
    /// Kayıtlar sohbet ekranında kart / tablo olarak gösterilsin mi; yalnız sayı ya da özet istenen çağrıda false.
    /// </summary>
    public bool IsShownOnScreen { get; init; } = true;

    /// <summary>
    /// Aracın modele verilmek üzere kendi hazırladığı sonuç; boşsa <see cref="DataJson"/> özetlenir (ilk satırlar, ilk alanlar).
    /// </summary>
    public string? ModelResultJson { get; init; }

    /// <summary>
    /// Modele <see cref="DataJson"/> yerine önizlenecek kısa kayıtlar (beden / renk gibi iç içe bilgi düzleştirilmiş). Önizleme
    /// satır ve uzunluk sınırını aynı uygular, iç listeleri ise kesmez. Ekrandaki kart ve tablo <see cref="DataJson"/>'dan çizilir.
    /// </summary>
    public string? ModelDataJson { get; init; }

    public static MarketplaceToolResult Ok(string provider, string toolName, string dataJson, int? rowCount = null)
        => new(true, provider, toolName, dataJson, rowCount, null);

    public static MarketplaceToolResult Fail(string provider, string toolName, string errorMessage)
        => new(false, provider, toolName, null, null, errorMessage);
}
