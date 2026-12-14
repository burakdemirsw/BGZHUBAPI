using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.OrderTracking;
using Extension.Application.Services;
using Microsoft.EntityFrameworkCore;
using Wms.Application.DTOs.Return;
using Wms.Application.Services;
using Wms.Domain.Entities;
using Wms.Domain.Entities.ReadOnly;
using Wms.Domain.Exceptions;
using Wms.Persistance.Context;

namespace Wms.Persistance.Concretes.Services.Queries
{
    /// <inheritdoc />
    public sealed class WmsOrderTrackingPromotionService : IWmsOrderTrackingPromotionService
    {
        private const int MaxTitleLength = 80;
        private const int MaxTextLength = 200;
        private const int MaxButtonTextLength = 30;
        private const int MaxUrlLength = 500;

        /// <summary>Sayfada gösterilen en fazla ürün.</summary>
        private const int ProductCount = 8;

        /// <summary>Şeridin son günü Türkiye saatine göre hesaplanır (yaz / kış farkı yok).</summary>
        private static readonly TimeSpan TurkeyOffset = TimeSpan.FromHours(3);

        private readonly WmsDbContext _context;
        private readonly IOrderRecommendationService _recommendationService;

        public WmsOrderTrackingPromotionService(WmsDbContext context, IOrderRecommendationService recommendationService)
        {
            _context = context;
            _recommendationService = recommendationService;
        }

        /// <inheritdoc />
        public async Task<WmsOrderTrackingPromotionDto> GetAsync(Guid companyId, CancellationToken cancellationToken = default)
        {
            var row = await _context.Set<WmsOrderTrackingPromotion>().AsNoTracking()
                .FirstOrDefaultAsync(p => p.CompanyId == companyId, cancellationToken);
            return row is null ? WmsOrderTrackingPromotionDto.Default : ToDto(row);
        }

        /// <inheritdoc />
        public async Task ApplyAsync(
            Guid userId,
            Guid companyId,
            WmsOrderTrackingPromotionDto promotion,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(promotion);

            var values = Normalize(promotion);
            var row = await _context.Set<WmsOrderTrackingPromotion>()
                .FirstOrDefaultAsync(p => p.CompanyId == companyId, cancellationToken);
            if (values == (row is null ? WmsOrderTrackingPromotionDto.Default : ToDto(row)))
                return;

            var now = DateTime.UtcNow;
            if (row is null)
            {
                row = new WmsOrderTrackingPromotion
                {
                    Id = Guid.NewGuid(),
                    CompanyId = companyId,
                    CreatedUserId = userId,
                    CreatedDate = now
                };
                _context.Set<WmsOrderTrackingPromotion>().Add(row);
            }

            row.IsBannerEnabled = values.IsBannerEnabled;
            row.BannerTitle = values.BannerTitle;
            row.BannerText = values.BannerText;
            row.BannerButtonText = values.BannerButtonText;
            row.BannerUrl = values.BannerUrl;
            row.BannerImageUrl = values.BannerImageUrl;
            row.BannerEndDate = values.BannerEndDate;
            row.IsProductsEnabled = values.IsProductsEnabled;
            row.ProductsTitle = values.ProductsTitle;
            row.ProductSource = values.ProductSource;
            row.LastUpdatedUserId = userId;
            row.UpdatedDate = now;
        }

        /// <inheritdoc />
        public async Task<WmsOrderTrackingPromotionsResponse> GetForOrderAsync(
            Guid companyId,
            Guid extensionId,
            string orderNumber,
            CancellationToken cancellationToken = default)
        {
            var promotion = await GetAsync(companyId, cancellationToken);
            return new WmsOrderTrackingPromotionsResponse(
                ToBanner(promotion),
                promotion.ProductsTitle,
                promotion.IsProductsEnabled && !string.IsNullOrWhiteSpace(orderNumber)
                    ? await GetProductsAsync(companyId, extensionId, orderNumber.Trim(), promotion.ProductSource, cancellationToken)
                    : []);
        }

        private async Task<WmsOrderTrackingPromotedProductResponse[]> GetProductsAsync(
            Guid companyId,
            Guid extensionId,
            string orderNumber,
            string source,
            CancellationToken cancellationToken)
        {
            var extensionCode = await _context.Set<ExtensionRef>().AsNoTracking()
                .Where(e => e.Id == extensionId)
                .Select(e => e.Code)
                .FirstOrDefaultAsync(cancellationToken);
            if (extensionCode is null)
                return [];

            var products = await _recommendationService.GetAsync(
                companyId, extensionCode, new OrderRecommendationQuery(orderNumber, source, ProductCount), cancellationToken);
            return products
                .Select(p => new WmsOrderTrackingPromotedProductResponse(
                    p.Name, p.Url, p.ImageUrl, p.Price, p.ListPrice, p.CurrencyCode))
                .ToArray();
        }

        private static WmsOrderTrackingBannerResponse? ToBanner(WmsOrderTrackingPromotionDto promotion)
        {
            var today = DateOnly.FromDateTime(DateTime.UtcNow.Add(TurkeyOffset));
            return promotion.IsBannerEnabled && (promotion.BannerEndDate is not { } endDate || endDate >= today)
                ? new WmsOrderTrackingBannerResponse(
                    promotion.BannerTitle, promotion.BannerText, promotion.BannerButtonText, promotion.BannerUrl, promotion.BannerImageUrl)
                : null;
        }

        // ── Doğrulama ──

        private static WmsOrderTrackingPromotionDto Normalize(WmsOrderTrackingPromotionDto promotion)
        {
            var values = promotion with
            {
                BannerTitle = Text("Kampanya başlığı", promotion.BannerTitle, MaxTitleLength),
                BannerText = Text("Kampanya açıklaması", promotion.BannerText, MaxTextLength),
                BannerButtonText = Text("Kampanya düğmesinin yazısı", promotion.BannerButtonText, MaxButtonTextLength),
                BannerUrl = Url("Kampanya bağlantısı", promotion.BannerUrl),
                BannerImageUrl = Url("Kampanya görselinin adresi", promotion.BannerImageUrl),
                ProductsTitle = Text("Önerilen ürünlerin başlığı", promotion.ProductsTitle, MaxTitleLength)
            };

            if (values is { IsBannerEnabled: true, BannerTitle: null, BannerImageUrl: null })
                throw WmsErrors.OrderTrackingPanelSettingInvalid("Kampanya şeridi için başlık yazın ya da görsel adresi girin.");
            if (!OrderRecommendationSources.All.Contains(values.ProductSource))
                throw WmsErrors.OrderTrackingPanelSettingInvalid("Önerilecek ürünlerin nereden seçileceği geçersiz.");

            return values;
        }

        private static string? Text(string label, string? value, int maxLength)
        {
            var text = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
            return text is null || text.Length <= maxLength
                ? text
                : throw WmsErrors.OrderTrackingPanelSettingInvalid($"{label} en fazla {maxLength} karakter olabilir.");
        }

        /// <summary>Yalnız https: sayfa güvenli bağlantıyla açılır, http görseli tarayıcı göstermez.</summary>
        private static string? Url(string label, string? value)
        {
            var text = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
            return text is null
                || (text.Length <= MaxUrlLength && Uri.TryCreate(text, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps)
                ? text
                : throw WmsErrors.OrderTrackingPanelSettingInvalid($"{label} https:// ile başlayan geçerli bir adres olmalı.");
        }

        private static WmsOrderTrackingPromotionDto ToDto(WmsOrderTrackingPromotion row) =>
            new(row.IsBannerEnabled, row.BannerTitle, row.BannerText, row.BannerButtonText, row.BannerUrl, row.BannerImageUrl,
                row.BannerEndDate, row.IsProductsEnabled, row.ProductsTitle, row.ProductSource);
    }
}
