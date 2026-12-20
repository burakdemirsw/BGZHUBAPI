using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Wms.Application.DTOs.Item;
using Wms.Application.Services;
using Wms.Domain.Entities;
using Wms.Domain.Exceptions;
using Wms.Persistance.Context;

namespace Wms.Persistance.Concretes.Services.Items
{
    /// <inheritdoc cref="IWmsItemTextileCareService" />
    /// <remarks>
    /// Talimat Nebim'deki gibi ürün + renk + ülke + grup başına tek semboldür (renk boşsa bütün renklerin talimatı). Ekran bir talimatı
    /// bütün olarak gönderir; gönderilmeyen grubun sembolü silinir.
    /// </remarks>
    public sealed class WmsItemTextileCareService(WmsDbContext context) : IWmsItemTextileCareService
    {
        private const string Lang = WmsItemWrite.Lang;
        private const string DefaultCountryCode = "TR";
        private const int CountryCodeMaxLength = 10;

        /// <inheritdoc />
        public async Task<List<WmsTextileCareGroupOption>> GetSymbolsAsync(CancellationToken cancellationToken = default)
        {
            var groupNames = await context.Set<WmsTextileCareSymbolGrDesc>().AsNoTracking()
                .Where(d => d.LangCode == Lang)
                .ToDictionaryAsync(d => d.TextileCareSymbolGrCode, d => d.TextileCareSymbolGrDescription, cancellationToken);
            var symbolNames = (await context.Set<WmsTextileCareSymbolDesc>().AsNoTracking()
                    .Where(d => d.LangCode == Lang)
                    .Select(d => new { d.TextileCareSymbolGrCode, d.TextileCareSymbolCode, d.TextileCareSymbolDescription })
                    .ToListAsync(cancellationToken))
                .ToDictionary(d => (d.TextileCareSymbolGrCode, d.TextileCareSymbolCode), d => d.TextileCareSymbolDescription);
            var symbols = await context.Set<WmsTextileCareSymbol>().AsNoTracking()
                .OrderBy(s => s.TextileCareSymbolGrCode)
                .ThenBy(s => s.TextileCareSymbolCode)
                .ToListAsync(cancellationToken);
            var groups = await context.Set<WmsTextileCareSymbolGr>().AsNoTracking()
                .OrderBy(g => g.TextileCareSymbolGrCode)
                .ToListAsync(cancellationToken);

            return groups.Select(g => new WmsTextileCareGroupOption(
                    g.TextileCareSymbolGrCode,
                    groupNames.GetValueOrDefault(g.TextileCareSymbolGrCode),
                    g.IsActive,
                    symbols.Where(s => s.TextileCareSymbolGrCode == g.TextileCareSymbolGrCode)
                        .Select(s => new WmsTextileCareSymbolOption(
                            s.TextileCareSymbolCode,
                            symbolNames.GetValueOrDefault((s.TextileCareSymbolGrCode, s.TextileCareSymbolCode)),
                            ImageDataUrl(s.TextileCareSymbolImage),
                            s.IsActive))
                        .ToList()))
                .ToList();
        }

        /// <inheritdoc />
        public async Task SaveAsync(Guid id, WmsItemTextileCareSaveRequest request, Guid userId, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(request);
            var picks = request.Symbols ?? [];
            if (picks.GroupBy(p => p.TextileCareSymbolGrCode).Any(g => g.Count() > 1))
                throw WmsErrors.ItemTextileCareGroupRepeated;

            await WmsItemWrite.InTransactionAsync(context, async ct =>
            {
                var item = await WmsItemWrite.LoadItemAsync(context, id, ct);
                var stamp = WmsItemWrite.Stamp(item.CompanyId, userId);
                var colorCode = WmsItemWrite.Clean(request.ColorCode, WmsItemWrite.CodeMaxLength);
                var countryCode = WmsItemWrite.Clean(request.CountryCode, CountryCodeMaxLength)?.ToUpperInvariant() ?? DefaultCountryCode;

                if (colorCode is not null && !await context.Set<WmsItemVariant>().AnyAsync(v =>
                        v.CompanyId == item.CompanyId && v.ItemCode == item.ItemCode && v.ColorCode == colorCode, ct))
                    throw WmsErrors.ItemTextileCareColorNotInItem;
                if (!await context.Set<WmsCountry>().AnyAsync(c => c.CountryCode == countryCode, ct))
                    throw WmsErrors.ItemCardInvalidOption("ülke");

                var rows = context.Set<WmsItemTextileCareSymbol>();
                var existing = await rows
                    .Where(r => r.CompanyId == item.CompanyId && r.ItemCode == item.ItemCode && r.ColorCode == colorCode && r.CountryCode == countryCode)
                    .ToListAsync(ct);

                // Yeni seçilen sembol aktif olmalı; talimatta zaten duran sembol pasife alınmış olsa da korunur.
                var groupCodes = picks.Select(p => p.TextileCareSymbolGrCode).Distinct().ToList();
                var activeGroups = context.Set<WmsTextileCareSymbolGr>().Where(g => g.IsActive).Select(g => g.TextileCareSymbolGrCode);
                var usable = (await context.Set<WmsTextileCareSymbol>().AsNoTracking()
                        .Where(s => groupCodes.Contains(s.TextileCareSymbolGrCode) && s.IsActive && activeGroups.Contains(s.TextileCareSymbolGrCode))
                        .Select(s => new { s.TextileCareSymbolGrCode, s.TextileCareSymbolCode })
                        .ToListAsync(ct))
                    .Select(s => (s.TextileCareSymbolGrCode, s.TextileCareSymbolCode))
                    .Concat(existing.Select(r => (r.TextileCareSymbolGrCode, r.TextileCareSymbolCode)))
                    .ToHashSet();
                if (picks.Any(p => !usable.Contains((p.TextileCareSymbolGrCode, p.TextileCareSymbolCode))))
                    throw WmsErrors.ItemTextileCareSymbolNotFound;

                foreach (var row in existing.Where(r => picks.All(p => p.TextileCareSymbolGrCode != r.TextileCareSymbolGrCode)))
                    rows.Remove(row);

                foreach (var pick in picks)
                {
                    var row = existing.FirstOrDefault(r => r.TextileCareSymbolGrCode == pick.TextileCareSymbolGrCode);
                    if (row is null)
                    {
                        rows.Add(new WmsItemTextileCareSymbol
                        {
                            Id = Guid.NewGuid(),
                            CompanyId = item.CompanyId,
                            ItemCode = item.ItemCode,
                            ColorCode = colorCode,
                            CountryCode = countryCode,
                            TextileCareSymbolGrCode = pick.TextileCareSymbolGrCode,
                            TextileCareSymbolCode = pick.TextileCareSymbolCode,
                            CreatedUserId = userId,
                            LastUpdatedUserId = userId,
                            CreatedDate = stamp.Now,
                            UpdatedDate = stamp.Now
                        });
                    }
                    else if (row.TextileCareSymbolCode != pick.TextileCareSymbolCode)
                    {
                        row.TextileCareSymbolCode = pick.TextileCareSymbolCode;
                        row.LastUpdatedUserId = userId;
                        row.UpdatedDate = stamp.Now;
                    }
                }
            }, cancellationToken);
        }

        /// <summary>Resmi ekranda doğrudan gösterilecek adrese çevirir; tür ilk baytlardan anlaşılır (Nebim'de JPEG).</summary>
        private static string? ImageDataUrl(byte[]? image)
        {
            if (image is not { Length: > 4 })
                return null;

            var mime = image[0] == 0x89 && image[1] == 0x50 ? "image/png"
                : image[0] == 0x42 && image[1] == 0x4D ? "image/bmp"
                : image[0] == 0x47 && image[1] == 0x49 ? "image/gif"
                : "image/jpeg";
            return $"data:{mime};base64,{Convert.ToBase64String(image)}";
        }
    }
}
