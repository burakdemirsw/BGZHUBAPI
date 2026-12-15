using System;
using System.Linq;
using System.Text;
using SmartAlerts.Domain.Entities;
using SmartAlerts.Persistance.Concretes.Services.Common;
using SmartAlerts.Persistance.Context.Configurations;
using Storefront.Application.DTOs.Catalog;

namespace SmartAlerts.Persistance.Concretes.Services.Reading;

/// <summary>Ürünün okunan stoğunu ve fiyatını kayda işler; düşen fiyatın önceki değerini saklar.</summary>
internal static class SmartAlertProductState
{
    /// <summary>Ardışık düşüşler bu süre içindeyse ilk fiyata göre ölçülür (ör. 100 → 70 → 40).</summary>
    private static readonly TimeSpan ReferenceWindow = TimeSpan.FromDays(3);

    /// <summary>Stok takibi yapılmayan bedene yazılan çok büyük adetler toplamda taşmasın diye üst sınır.</summary>
    private const int MaxStock = 100_000_000;

    public static void Apply(SmartAlertProduct product, StorefrontCatalogProductModel item, Uri? siteUri, DateTime now)
    {
        // Bazı siteler stoğu biten ürünü kendiliğinden satışa kapatır; o zaman stok bütün bedenlerden okunur.
        var active = item.ActiveVariants.ToList();
        var variants = item.IsActive && active.Count > 0 ? active : item.Variants;

        product.Name = SmartAlertText.Clean(item.Name, SmartAlertColumnLengths.ProductName) ?? "Ürün";
        product.ProductUrl = ResolveUrl(siteUri, item.ProductUrl) ?? product.ProductUrl;
        product.StockCode = SmartAlertText.Clean(
            item.Variants.Select(v => v.StockCode).FirstOrDefault(code => !string.IsNullOrWhiteSpace(code)), SmartAlertColumnLengths.ProductCode);
        product.SearchCodes = SearchCodesOf(item);
        product.IsActive = item.IsActive;
        product.IsRemoved = false;
        product.SellsWithoutStock = variants.Any(v => v.SellsWithoutStock);
        product.StockQuantity = (int)Math.Min(variants.Sum(v => (long)Math.Max(v.StockQuantity, 0)), MaxStock);

        if (item.IsActive && active.MinBy(v => v.Price) is { } cheapest)
            ApplyPrice(product, cheapest.Price, cheapest.CurrencyCode, now);
    }

    /// <summary>Önce stok kodları, sonra barkodlar; sığmayan kodlar yazılmaz (kod ortadan bölünmez).</summary>
    private static string? SearchCodesOf(StorefrontCatalogProductModel item)
    {
        var codes = item.Variants.Select(v => v.StockCode)
            .Concat(item.Variants.SelectMany(v => v.Barcodes.Prepend(v.Barcode)))
            .Where(code => !string.IsNullOrWhiteSpace(code))
            .Select(code => code!.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase);

        var text = new StringBuilder();
        foreach (var code in codes)
        {
            if (text.Length + code.Length + 1 > SmartAlertColumnLengths.SearchCodes)
                break;
            text.Append(text.Length == 0 ? string.Empty : " ").Append(code);
        }

        return text.Length == 0 ? null : text.ToString();
    }

    private static void ApplyPrice(SmartAlertProduct product, decimal price, string currencyCode, DateTime now)
    {
        // Para birimi değiştiyse eski fiyatla karşılaştırılmaz.
        if (product.Price is not { } previous || !string.Equals(product.CurrencyCode, currencyCode, StringComparison.OrdinalIgnoreCase))
        {
            product.ReferencePrice = null;
            product.ReferencePriceDate = null;
        }
        else if (price < previous)
        {
            if (product.ReferencePrice is not { } reference || reference < previous || product.ReferencePriceDate < now - ReferenceWindow)
            {
                product.ReferencePrice = previous;
                product.ReferencePriceDate = now;
            }
        }
        else if (product.ReferencePrice is { } reference && price >= reference)
        {
            // Fiyat eski yerine döndü.
            product.ReferencePrice = null;
            product.ReferencePriceDate = null;
        }

        product.Price = price;
        product.CurrencyCode = currencyCode;
    }

    private static string? ResolveUrl(Uri? siteUri, string? url)
    {
        if (string.IsNullOrWhiteSpace(url))
            return null;

        var text = url.Trim();
        var isResolved = siteUri is null ? Uri.TryCreate(text, UriKind.Absolute, out var resolved) : Uri.TryCreate(siteUri, text, out resolved);
        if (!isResolved || (resolved!.Scheme != Uri.UriSchemeHttp && resolved.Scheme != Uri.UriSchemeHttps))
            return null;

        var address = resolved.ToString();
        return address.Length <= SmartAlertColumnLengths.Url ? address : null;
    }
}
