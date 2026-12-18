using System;
using System.Collections.Generic;
using System.Linq;
using SmartAlerts.Domain.Entities;
using SmartAlerts.Persistance.Concretes.Services.Common;
using SmartAlerts.Persistance.Concretes.Services.Triggers;
using SmartAlerts.Persistance.Context.Configurations;
using Storefront.Application.DTOs.Catalog;

namespace SmartAlerts.Persistance.Concretes.Services.Reading;

/// <summary>
/// Ürünün okunan varyasyonlarını (beden / renk) kayda işler ve her birinin stok değişikliğini döner. Sitede artık olmayan
/// varyasyon kalkmış sayılır (açık stok uyarısı kapanır). Varyasyonu okunamayan üründe stok değişikliği ürünün kendisidir.
/// </summary>
internal static class SmartAlertVariantState
{
    private const string DefaultLabel = "Standart";

    /// <summary>Stok takibi yapılmayan bedene yazılan çok büyük adetler taşmasın diye üst sınır.</summary>
    private const int MaxStock = 100_000_000;

    /// <param name="product">Okunan son hâli işlenmiş ürün.</param>
    /// <param name="productBefore">Ürünün önceki hâli; ilk kez okunduysa null.</param>
    /// <param name="saved">Ürünün kayıtlı varyasyonları (değişiklikleri izlenir).</param>
    /// <param name="added">Yeni varyasyonlar buna eklenir; çağıran kaydeder.</param>
    public static List<SmartAlertStockChange> Apply(
        SmartAlertProduct product,
        SmartAlertProductSnapshot? productBefore,
        IReadOnlyCollection<SmartAlertProductVariant> saved,
        StorefrontCatalogProductModel item,
        DateTime now,
        List<SmartAlertProductVariant> added)
    {
        var byExternalId = saved
            .GroupBy(v => v.ExternalVariantId, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var rows = new List<(SmartAlertProductVariant Variant, SmartAlertStockState? Before)>();
        foreach (var variant in item.Variants)
        {
            var externalId = variant.ExternalVariantId?.Trim();
            if (externalId is not { Length: > 0 and <= SmartAlertColumnLengths.ExternalId } || !seen.Add(externalId))
                continue;

            SmartAlertStockState? before = null;
            if (byExternalId.TryGetValue(externalId, out var row))
            {
                before = StateOf(row, productBefore?.IsActive ?? false, productBefore?.IsRemoved ?? false);
            }
            else
            {
                row = new SmartAlertProductVariant
                {
                    Id = Guid.NewGuid(),
                    CompanyId = product.CompanyId,
                    ProductId = product.Id,
                    ExternalVariantId = externalId,
                    CreatedDate = now
                };
                added.Add(row);
            }

            row.Label = SmartAlertText.Clean(variant.Label, SmartAlertColumnLengths.VariantLabel) ?? DefaultLabel;
            row.StockCode = SmartAlertText.Clean(variant.StockCode, SmartAlertColumnLengths.ProductCode);
            row.Barcode = SmartAlertText.Clean(
                variant.Barcodes.Prepend(variant.Barcode).FirstOrDefault(code => !string.IsNullOrWhiteSpace(code)), SmartAlertColumnLengths.ProductCode);
            row.SortOrder = rows.Count;
            row.IsActive = variant.IsActive;
            row.IsRemoved = false;
            row.StockQuantity = Math.Clamp(variant.StockQuantity, 0, MaxStock);
            row.SellsWithoutStock = variant.SellsWithoutStock;
            row.UpdatedDate = now;
            rows.Add((row, before));
        }

        foreach (var row in saved.Where(v => !v.IsRemoved && !seen.Contains(v.ExternalVariantId)))
        {
            var before = StateOf(row, productBefore?.IsActive ?? false, productBefore?.IsRemoved ?? false);
            row.IsRemoved = true;
            row.IsActive = false;
            row.UpdatedDate = now;
            rows.Add((row, before));
        }

        if (rows.Count == 0)
            return [ProductStock(product, productBefore)];

        // Tek varyasyonlu üründe ("Standart") başlık yalnız ürünün adıdır.
        var showLabel = rows.Count(r => !r.Variant.IsRemoved) > 1;
        return rows
            .Select(r => new SmartAlertStockChange(
                r.Before,
                StateOf(r.Variant, product.IsActive, product.IsRemoved),
                product.Id,
                r.Variant.Id,
                showLabel ? $"{product.Name} · {r.Variant.Label}" : product.Name,
                product.CompanyExtensionId,
                product.ProductUrl))
            .ToList();
    }

    /// <summary>Varyasyonu okunamayan ürünün stok değişikliği: ürünün bütün bedenlerinin toplamı.</summary>
    private static SmartAlertStockChange ProductStock(SmartAlertProduct product, SmartAlertProductSnapshot? before) => new(
        before is null ? null : new SmartAlertStockState(before.StockQuantity, before.IsActive, before.IsRemoved, before.SellsWithoutStock),
        new SmartAlertStockState(product.StockQuantity, product.IsActive, product.IsRemoved, product.SellsWithoutStock),
        product.Id,
        null,
        product.Name,
        product.CompanyExtensionId,
        product.ProductUrl);

    private static SmartAlertStockState StateOf(SmartAlertProductVariant variant, bool isProductActive, bool isProductRemoved)
        => new(variant.StockQuantity, isProductActive && variant.IsActive, isProductRemoved || variant.IsRemoved, variant.SellsWithoutStock);
}
