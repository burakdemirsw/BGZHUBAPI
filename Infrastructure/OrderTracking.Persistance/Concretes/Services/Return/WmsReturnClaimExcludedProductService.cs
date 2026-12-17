using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using OrderTracking.Application.DTOs.Return;
using OrderTracking.Application.Services;
using Wms.Domain.Entities;
using Wms.Domain.Exceptions;
using Wms.Persistance.Context;

namespace OrderTracking.Persistance.Concretes.Services.Return
{
    /// <inheritdoc />
    public sealed class WmsReturnClaimExcludedProductService : IWmsReturnClaimExcludedProductService
    {
        /// <summary><c>MatchType</c>: stok kodu ya da barkod birebir.</summary>
        private const string CodeType = "code";

        /// <summary><c>MatchType</c>: ürün adında geçen kelime.</summary>
        private const string NameType = "name";

        // Ekran (settings-form.ts → PANEL_LIMITS.excluded) aynı sınırları denetler.
        private const int MaxCodeCount = 500;
        private const int MaxCodeLength = 100;
        private const int MaxKeywordCount = 50;
        private const int MinKeywordLength = 2;
        private const int MaxKeywordLength = 50;

        private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");

        private readonly WmsHubDbContext _context;

        public WmsReturnClaimExcludedProductService(WmsHubDbContext context)
        {
            _context = context;
        }

        /// <inheritdoc />
        public async Task<WmsReturnClaimExcludedProductsDto> GetAsync(Guid companyId, CancellationToken cancellationToken = default)
        {
            var rows = await _context.Set<WmsReturnClaimExcludedProduct>().AsNoTracking()
                .Where(p => p.CompanyId == companyId)
                .Select(p => new { p.MatchType, p.MatchValue })
                .ToListAsync(cancellationToken);
            if (rows.Count == 0)
                return WmsReturnClaimExcludedProductsDto.Empty;

            return new WmsReturnClaimExcludedProductsDto(
                rows.Where(r => r.MatchType == CodeType).Select(r => r.MatchValue).Order(StringComparer.OrdinalIgnoreCase).ToList(),
                rows.Where(r => r.MatchType == NameType).Select(r => r.MatchValue).Order(StringComparer.Create(Turkish, true)).ToList());
        }

        /// <inheritdoc />
        public async Task ApplyAsync(
            Guid userId,
            Guid companyId,
            WmsReturnClaimExcludedProductsDto products,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(products);

            var desired = Normalize(products);
            var rows = await _context.Set<WmsReturnClaimExcludedProduct>()
                .Where(p => p.CompanyId == companyId)
                .ToListAsync(cancellationToken);

            var kept = new HashSet<(string Type, string Value)>();
            foreach (var row in rows)
            {
                if (desired.Contains((row.MatchType, row.MatchValue)) && kept.Add((row.MatchType, row.MatchValue)))
                    continue;
                _context.Set<WmsReturnClaimExcludedProduct>().Remove(row);
            }

            var now = DateTime.UtcNow;
            foreach (var (type, value) in desired.Where(d => !kept.Contains(d)))
            {
                _context.Set<WmsReturnClaimExcludedProduct>().Add(new WmsReturnClaimExcludedProduct
                {
                    Id = Guid.NewGuid(),
                    CompanyId = companyId,
                    MatchType = type,
                    MatchValue = value,
                    CreatedUserId = userId,
                    LastUpdatedUserId = userId,
                    CreatedDate = now,
                    UpdatedDate = now
                });
            }
        }

        /// <summary>Boş değerler atılır, tekrarlanan değerden (büyük / küçük harf fark etmez) ilki kalır.</summary>
        private static List<(string Type, string Value)> Normalize(WmsReturnClaimExcludedProductsDto products)
        {
            var codes = Distinct(products.Codes, StringComparer.OrdinalIgnoreCase);
            var keywords = Distinct(products.Keywords, StringComparer.Create(Turkish, true));

            if (codes.Count > MaxCodeCount)
                throw WmsErrors.OrderTrackingPanelSettingInvalid($"İade edilemeyen ürünlere en fazla {MaxCodeCount} stok kodu ya da barkod yazılabilir.");
            if (codes.FirstOrDefault(c => c.Length > MaxCodeLength) is { } longCode)
                throw WmsErrors.OrderTrackingPanelSettingInvalid($"\"{Shorten(longCode)}\": stok kodu ya da barkod en fazla {MaxCodeLength} karakter olabilir.");
            if (keywords.Count > MaxKeywordCount)
                throw WmsErrors.OrderTrackingPanelSettingInvalid($"İade edilemeyen ürünlere en fazla {MaxKeywordCount} kelime yazılabilir.");
            if (keywords.FirstOrDefault(k => k.Length is < MinKeywordLength or > MaxKeywordLength) is { } badKeyword)
                throw WmsErrors.OrderTrackingPanelSettingInvalid($"\"{Shorten(badKeyword)}\": kelime {MinKeywordLength} ile {MaxKeywordLength} karakter arasında olmalı.");

            return [.. codes.Select(c => (CodeType, c)), .. keywords.Select(k => (NameType, k))];
        }

        private static List<string> Distinct(IReadOnlyList<string>? values, StringComparer comparer) =>
            (values ?? [])
                .Where(v => !string.IsNullOrWhiteSpace(v))
                .Select(v => v.Trim())
                .Distinct(comparer)
                .ToList();

        private static string Shorten(string value) => value.Length <= 30 ? value : value[..30] + "…";
    }
}
