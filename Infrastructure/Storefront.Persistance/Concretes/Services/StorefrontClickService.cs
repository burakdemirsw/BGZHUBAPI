using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Storefront.Application.DTOs.Widget;
using Storefront.Application.Repositories;
using Storefront.Application.Services;
using Storefront.Domain.Constants;
using Storefront.Domain.Entities;
using Storefront.Domain.Exceptions;
using Storefront.Persistance.Concretes.Services.Common;

namespace Storefront.Persistance.Concretes.Services;

/// <inheritdoc />
public class StorefrontClickService(
    IStorefrontRepository<StorefrontClick> clickRepository,
    IStorefrontRepository<StorefrontWidget> widgetRepository,
    IStorefrontRepository<StorefrontCatalogProduct> productRepository,
    IStorefrontReferenceRepository referenceRepository,
    IStorefrontShortcutService shortcutService) : IStorefrontClickService
{
    private const int MaxDays = 366;
    private const int TopProductCount = 10;
    /// <summary>Rapordan çıkarılabilecek tür sayısı; bilinen türlerin hepsi sığar, uydurma uzun listeyi keser.</summary>
    private const int MaxExcludedTypes = 20;
    /// <summary>Bütün ürün düğmelerinin türü bununla başlar.</summary>
    private const string ProductTypePrefix = "product_";

    private static readonly string[] Placements =
    [
        StorefrontCodes.ClickPlacements.Launcher,
        StorefrontCodes.ClickPlacements.Teaser,
        StorefrontCodes.ClickPlacements.Chat,
        StorefrontCodes.ClickPlacements.Assistant,
        StorefrontCodes.ClickPlacements.ProductCard,
        StorefrontCodes.ClickPlacements.ProductSheet,
        StorefrontCodes.ClickPlacements.Footer,
        StorefrontCodes.ClickPlacements.ProductPage,
        StorefrontCodes.ClickPlacements.CartAdded,
        StorefrontCodes.ClickPlacements.ProductTeaser,
        StorefrontCodes.ClickPlacements.CartTeaser,
        StorefrontCodes.ClickPlacements.Header,
    ];

    private static readonly string[] ProductActions =
    [
        StorefrontCodes.ClickTypes.ProductDetails,
        StorefrontCodes.ClickTypes.ProductCart,
        StorefrontCodes.ClickTypes.ProductSite,
        StorefrontCodes.ClickTypes.ProductSize,
        StorefrontCodes.ClickTypes.ProductAlert,
        StorefrontCodes.ClickTypes.ProductTryOn,
        StorefrontCodes.ClickTypes.ProductDelivery,
        StorefrontCodes.ClickTypes.ProductCombine,
    ];

    /// <summary>Yönlendirme olmayan tıklamalar; her biri tek satırdır.</summary>
    private static readonly string[] FixedTypes = [StorefrontCodes.ClickTypes.ChatOpen, .. ProductActions, StorefrontCodes.ClickTypes.PoweredBy];

    /// <summary>Tıklanan şey; aynı türde birden çok yönlendirme Target ile ayrılır.</summary>
    private sealed record ClickTarget(string Type, string? Label, string? Target);

    /// <inheritdoc />
    public async Task RecordAsync(StorefrontWidget widget, StorefrontClickRequest request, CancellationToken cancellationToken = default)
    {
        if (request.VisitorId == Guid.Empty || !Placements.Contains(request.Placement))
            return;
        if (await ResolveTargetAsync(widget, request, cancellationToken) is not { } target)
            return;

        var now = DateTime.UtcNow;
        await clickRepository.AddAsync(new StorefrontClick
        {
            Id = Guid.NewGuid(),
            CompanyId = widget.CompanyId,
            VisitorId = request.VisitorId,
            ClickType = target.Type,
            Placement = request.Placement,
            Label = target.Label,
            Target = target.Target,
            CreatedDate = now,
            UpdatedDate = now,
        });
        await clickRepository.SaveChangesAsync();
    }

    /// <inheritdoc />
    public async Task<StorefrontClickStatsResponse> GetStatsAsync(Guid userId, StorefrontClickStatsRequest request, CancellationToken cancellationToken = default)
    {
        var companyId = await referenceRepository.GetUserCompanyIdAsync(userId, cancellationToken)
            ?? throw StorefrontErrors.CompanyNotResolved;
        var (from, to, days) = ResolvePeriod(request);
        // Rapordan çıkarılan türler (ör. "Bedenimi Bul"); bilinmeyen tür hiçbir tıklamaya uymadığı için etkisizdir.
        var excluded = (request.ExcludedTypes ?? [])
            .Where(type => !string.IsNullOrWhiteSpace(type))
            .Select(type => type.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(MaxExcludedTypes)
            .ToList();

        var clicks = clickRepository.GetWhere(
            c => c.CompanyId == companyId && c.CreatedDate >= from && c.CreatedDate < to && !excluded.Contains(c.ClickType), tracking: false);
        var shortcutClicks = clicks.Where(c => !FixedTypes.Contains(c.ClickType));

        // Ürün düğmesinde Target ürünün numarasıdır; düğme ürünlere bölünmeden tek satırda sayılır.
        var targetClicks = clicks.Select(c => new
        {
            c.ClickType,
            Target = c.ClickType.StartsWith(ProductTypePrefix) ? null : c.Target,
            c.Label,
            c.Placement,
            c.VisitorId,
            c.CreatedDate,
        });

        var rows = await targetClicks
            .GroupBy(c => new { c.ClickType, c.Target })
            .Select(g => new
            {
                g.Key.ClickType,
                g.Key.Target,
                // Yazısı sonradan değişen yönlendirme tek satırdır; ayarda duruyorsa zaten güncel yazısı gösterilir.
                Label = g.Max(c => c.Label),
                VisitorCount = g.Select(c => c.VisitorId).Distinct().Count(),
                ClickCount = g.Count(),
                LastClickDate = g.Max(c => c.CreatedDate),
            })
            .ToListAsync(cancellationToken);

        var placementRows = await targetClicks
            .GroupBy(c => new { c.ClickType, c.Target, c.Placement })
            .Select(g => new
            {
                g.Key.ClickType,
                g.Key.Target,
                g.Key.Placement,
                VisitorCount = g.Select(c => c.VisitorId).Distinct().Count(),
                ClickCount = g.Count(),
            })
            .ToListAsync(cancellationToken);

        var widget = await widgetRepository
            .GetWhere(w => w.CompanyId == companyId, tracking: false)
            .FirstOrDefaultAsync(cancellationToken);
        var current = GetCurrentTargets(widget)
            .Where(t => !excluded.Contains(t.Type, StringComparer.OrdinalIgnoreCase))
            .ToList();
        // Artık ayarda olmayan yönlendirmelerin geçmiş tıklamaları da görünür.
        var removed = rows
            .Where(r => !current.Any(t => IsSame(t, r.ClickType, r.Target)))
            .Select(r => new ClickTarget(r.ClickType, r.Label, r.Target));

        var items = current.Select(t => ToItem(t, isRemoved: false))
            .Concat(removed.Select(t => ToItem(t, isRemoved: true)))
            .ToList();

        return new StorefrontClickStatsResponse(
            days,
            await CountAsync(clicks, cancellationToken),
            await CountAsync(shortcutClicks, cancellationToken),
            items,
            widget is null ? [] : await GetTopProductsAsync(widget, clicks, cancellationToken));

        StorefrontClickItemResponse ToItem(ClickTarget target, bool isRemoved)
        {
            var row = rows.FirstOrDefault(r => IsSame(target, r.ClickType, r.Target));
            var placements = placementRows
                .Where(p => IsSame(target, p.ClickType, p.Target))
                .OrderByDescending(p => p.ClickCount)
                .Select(p => new StorefrontClickPlacementResponse(p.Placement, p.VisitorCount, p.ClickCount))
                .ToList();
            return new StorefrontClickItemResponse(
                target.Type, target.Label, target.Target, isRemoved,
                row?.VisitorCount ?? 0, row?.ClickCount ?? 0, row?.LastClickDate, placements);
        }
    }

    /// <summary>
    /// İstekteki Türkiye günlerinin UTC aralığı (bitiş günü dahil, To hariç) ve gün sayısı. Tarih verilmezse bugünle birlikte
    /// son Days gün.
    /// </summary>
    private static (DateTime From, DateTime To, int Days) ResolvePeriod(StorefrontClickStatsRequest request)
    {
        var end = (request.EndDate ?? StorefrontPanelPeriod.Today(DateTime.UtcNow)).Date;
        var start = request.StartDate?.Date ?? end.AddDays(1 - Math.Clamp(request.Days, 1, MaxDays));
        var days = (end - start).Days + 1;
        if (days < 1 || days > MaxDays)
            throw StorefrontErrors.ReportRangeInvalid(MaxDays);

        var period = StorefrontPanelPeriod.Create(start, end);
        return (period.From!.Value, period.To!.Value, days);
    }

    private static async Task<StorefrontClickCount> CountAsync(IQueryable<StorefrontClick> clicks, CancellationToken cancellationToken)
        => new(
            await clicks.Select(c => c.VisitorId).Distinct().CountAsync(cancellationToken),
            await clicks.CountAsync(cancellationToken));

    /// <summary>Şu an tıklanabilecekler: sohbeti açma, ürün düğmeleri, "Powered by" bağlantısı ve ayardaki yönlendirmeler.</summary>
    private List<ClickTarget> GetCurrentTargets(StorefrontWidget? widget)
    {
        var targets = FixedTypes.Select(type => new ClickTarget(type, null, null)).ToList();
        if (widget is null)
            return targets;

        // Aynı adres iki düğmede kullanılmışsa tıklamaları ayrılamaz; tek satırda toplanır.
        foreach (var target in shortcutService.GetSettings(widget).Select(ToTarget))
        {
            if (!targets.Any(t => IsSame(t, target.Type, target.Target)))
                targets.Add(target);
        }
        return targets;
    }

    /// <summary>En çok kişinin tıkladığı ürünler; dizinde olmayan (bağlı site değişmiş) ürün listelenmez.</summary>
    private async Task<IReadOnlyList<StorefrontClickProductResponse>> GetTopProductsAsync(
        StorefrontWidget widget, IQueryable<StorefrontClick> clicks, CancellationToken cancellationToken)
    {
        var catalog = productRepository.GetWhere(p => p.CompanyExtensionId == widget.CompanyExtensionId, tracking: false);
        var rows = await clicks
            .Where(c => c.ClickType.StartsWith(ProductTypePrefix) && catalog.Any(p => p.ExternalProductId == c.Target))
            .GroupBy(c => c.Target)
            .Select(g => new
            {
                ProductId = g.Key,
                VisitorCount = g.Select(c => c.VisitorId).Distinct().Count(),
                ClickCount = g.Count(),
                DetailsCount = g.Count(c => c.ClickType == StorefrontCodes.ClickTypes.ProductDetails),
                CartCount = g.Count(c => c.ClickType == StorefrontCodes.ClickTypes.ProductCart),
                SiteCount = g.Count(c => c.ClickType == StorefrontCodes.ClickTypes.ProductSite),
                SizeCount = g.Count(c => c.ClickType == StorefrontCodes.ClickTypes.ProductSize),
                AlertCount = g.Count(c => c.ClickType == StorefrontCodes.ClickTypes.ProductAlert),
                TryOnCount = g.Count(c => c.ClickType == StorefrontCodes.ClickTypes.ProductTryOn),
                DeliveryCount = g.Count(c => c.ClickType == StorefrontCodes.ClickTypes.ProductDelivery),
                CombineCount = g.Count(c => c.ClickType == StorefrontCodes.ClickTypes.ProductCombine),
            })
            .OrderByDescending(r => r.VisitorCount)
            .ThenByDescending(r => r.ClickCount)
            .ThenBy(r => r.ProductId)
            .Take(TopProductCount)
            .ToListAsync(cancellationToken);

        var ids = rows.Select(r => r.ProductId).ToList();
        var products = await catalog
            .Where(p => ids.Contains(p.ExternalProductId))
            .Select(p => new { p.ExternalProductId, p.Name, p.ProductUrl, p.ImageUrl })
            .ToDictionaryAsync(p => p.ExternalProductId, StringComparer.OrdinalIgnoreCase, cancellationToken);

        return rows
            .Where(r => products.ContainsKey(r.ProductId!))
            .Select(r =>
            {
                var product = products[r.ProductId!];
                return new StorefrontClickProductResponse(
                    product.Name, StorefrontDomainRules.ResolveSiteUrl(product.ProductUrl, widget.AllowedDomains), product.ImageUrl,
                    r.VisitorCount, r.ClickCount, r.DetailsCount, r.CartCount, r.SiteCount, r.SizeCount, r.AlertCount, r.TryOnCount,
                    r.DeliveryCount, r.CombineCount);
            })
            .ToList();
    }

    /// <summary>Sitedeki ürün numarasının dizindeki karşılığı; yoksa null (tıklama ürünsüz sayılır).</summary>
    private async Task<string?> FindProductIdAsync(StorefrontWidget widget, string? productId, CancellationToken cancellationToken)
    {
        var id = productId?.Trim();
        return string.IsNullOrEmpty(id)
            ? null
            : await productRepository
                .GetWhere(p => p.CompanyExtensionId == widget.CompanyExtensionId && p.ExternalProductId == id, tracking: false)
                .Select(p => p.ExternalProductId)
                .FirstOrDefaultAsync(cancellationToken);
    }

    /// <summary>"Powered by" bağlantısı, ürün düğmesi, sohbeti açma ya da istekteki adresin / sorunun ayardaki karşılığı; yoksa null.</summary>
    private async Task<ClickTarget?> ResolveTargetAsync(StorefrontWidget widget, StorefrontClickRequest request, CancellationToken cancellationToken)
    {
        if (request.Placement == StorefrontCodes.ClickPlacements.Footer)
            return new ClickTarget(StorefrontCodes.ClickTypes.PoweredBy, null, null);
        if (!string.IsNullOrWhiteSpace(request.ProductAction))
            return ProductActions.Contains(request.ProductAction)
                ? new ClickTarget(request.ProductAction, null, await FindProductIdAsync(widget, request.ProductId, cancellationToken))
                : null;
        if (string.IsNullOrWhiteSpace(request.Url) && string.IsNullOrWhiteSpace(request.Message))
            return new ClickTarget(StorefrontCodes.ClickTypes.ChatOpen, null, null);

        var settings = shortcutService.GetSettings(widget).Select(ToTarget).ToList();
        if (!string.IsNullOrWhiteSpace(request.Message))
            return settings.FirstOrDefault(t => IsSame(t, StorefrontCodes.ShortcutTypes.Message, request.Message.Trim()));

        var url = request.Url!.Trim();
        if (settings.FirstOrDefault(t => IsSame(t, StorefrontCodes.ShortcutTypes.Link, url)) is { } link)
            return link;

        // Sipariş takip düğmesi ayardan kaldırılmış olsa da asistan sayfayı gösterir.
        var pages = await shortcutService.GetAssistantLinksAsync(widget, cancellationToken);
        return pages.FirstOrDefault(p => p.Type == StorefrontCodes.ShortcutTypes.OrderTracking && string.Equals(p.Url, url, StringComparison.OrdinalIgnoreCase)) is { } tracking
            ? ToTarget(tracking)
            : null;
    }

    private static ClickTarget ToTarget(StorefrontShortcutSetting setting) => new(setting.Type, setting.Label, setting.Type switch
    {
        StorefrontCodes.ShortcutTypes.Link => setting.Url,
        StorefrontCodes.ShortcutTypes.Message => setting.Message,
        // Takip sayfasının adresini sunucu üretir; değişse de aynı yönlendirmedir.
        _ => null,
    });

    /// <summary>SQL Server'ın gruplaması gibi büyük / küçük harfe bakmaz.</summary>
    private static bool IsSame(ClickTarget target, string type, string? value)
        => target.Type == type && string.Equals(target.Target, value, StringComparison.OrdinalIgnoreCase);
}
