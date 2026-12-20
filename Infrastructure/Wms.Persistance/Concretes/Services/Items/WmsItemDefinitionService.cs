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
    /// <inheritdoc cref="IWmsItemDefinitionService" />
    /// <remarks>Açıklamalar Türkçe (TR) okunur ve yazılır; öteki dillerdeki açıklama satırlarına dokunulmaz.</remarks>
    public sealed class WmsItemDefinitionService(WmsDbContext context) : IWmsItemDefinitionService
    {
        private const string Lang = WmsItemWrite.Lang;
        private const int PriceTypeDescriptionMaxLength = 200;

        // ══════════════════════════════════════════════════════════════
        // Seçim listeleri
        // ══════════════════════════════════════════════════════════════

        /// <inheritdoc />
        public async Task<WmsItemFormOptions> GetFormOptionsAsync(Guid companyId, Guid userId, CancellationToken cancellationToken = default)
        {
            await EnsureDefaultsAsync(companyId, userId, cancellationToken);

            var itemTypeNames = await context.Set<WmsItemTypeDesc>().AsNoTracking()
                .Where(d => d.LangCode == Lang)
                .ToDictionaryAsync(d => d.ItemTypeCode, d => d.ItemTypeDescription, cancellationToken);
            var itemTypes = (await context.Set<WmsItemType>().AsNoTracking().OrderBy(t => t.ItemTypeCode).ToListAsync(cancellationToken))
                .Select(t => new WmsCodeOption(t.ItemTypeCode.ToString(), itemTypeNames.GetValueOrDefault(t.ItemTypeCode), t.IsActive))
                .ToList();

            var dimTypeNames = await context.Set<WmsItemDimTypeDesc>().AsNoTracking()
                .Where(d => d.LangCode == Lang)
                .ToDictionaryAsync(d => d.ItemDimTypeCode, d => d.ItemDimTypeDescription, cancellationToken);
            var dimTypes = (await context.Set<WmsItemDimType>().AsNoTracking().OrderBy(t => t.ItemDimTypeCode).ToListAsync(cancellationToken))
                .Select(t => new WmsCodeOption(t.ItemDimTypeCode.ToString(), dimTypeNames.GetValueOrDefault(t.ItemDimTypeCode), t.IsActive))
                .ToList();

            var units = await CodeOptionsAsync(
                context.Set<WmsUnitOfMeasure>().Where(u => u.CompanyId == companyId).Select(u => new CodeRow(u.UnitOfMeasureCode, u.IsActive, 0)),
                context.Set<WmsUnitOfMeasureDesc>().Where(d => d.CompanyId == companyId && d.LangCode == Lang).Select(d => new NameRow(d.UnitOfMeasureCode, d.UnitOfMeasureDescription)),
                cancellationToken);
            var taxGroups = await CodeOptionsAsync(
                context.Set<WmsItemTaxGr>().Where(t => t.CompanyId == companyId).Select(t => new CodeRow(t.ItemTaxGrCode, t.IsActive, 0)),
                context.Set<WmsItemTaxGrDesc>().Where(d => d.CompanyId == companyId && d.LangCode == Lang).Select(d => new NameRow(d.ItemTaxGrCode, d.ItemTaxGrDescription)),
                cancellationToken);
            var colors = await CodeOptionsAsync(
                context.Set<WmsColor>().Where(c => c.CompanyId == companyId).Select(c => new CodeRow(c.ColorCode, c.IsActive, c.SortOrder)),
                context.Set<WmsColorDesc>().Where(d => d.CompanyId == companyId && d.LangCode == Lang).Select(d => new NameRow(d.ColorCode, d.ColorDescription)),
                cancellationToken);
            var sizes = await CodeOptionsAsync(
                context.Set<WmsItemDim1>().Where(d => d.CompanyId == companyId).Select(d => new CodeRow(d.ItemDim1Code, d.IsActive, d.SortOrder)),
                context.Set<WmsItemDim1Desc>().Where(d => d.CompanyId == companyId && d.LangCode == Lang).Select(d => new NameRow(d.ItemDim1Code, d.ItemDim1Description)),
                cancellationToken);
            var currencies = await CodeOptionsAsync(
                context.Set<WmsCurrency>().Select(c => new CodeRow(c.CurrencyCode, c.IsActive, 0)),
                context.Set<WmsCurrencyDesc>().Where(d => d.LangCode == Lang).Select(d => new NameRow(d.CurrencyCode, d.CurrencyDescription)),
                cancellationToken);

            var languageNames = await context.Set<WmsDataLanguageDesc>().AsNoTracking()
                .Where(d => d.LangCode == Lang)
                .ToDictionaryAsync(d => d.DataLanguageCode, d => d.DataLanguageDescription, StringComparer.OrdinalIgnoreCase, cancellationToken);
            var languages = (await context.Set<WmsDataLanguage>().AsNoTracking().Where(l => l.IsActive).ToListAsync(cancellationToken))
                .OrderByDescending(l => l.IsRequired)
                .ThenBy(l => l.DataLanguageCode)
                .Select(l => new WmsLanguageOption(l.DataLanguageCode, languageNames.GetValueOrDefault(l.DataLanguageCode) ?? l.DataLanguageCode, l.IsRequired))
                .ToList();

            var barcodeTypes = await CodeOptionsAsync(
                context.Set<WmsItemBarcodeType>().Select(t => new CodeRow(t.BarcodeTypeCode, t.IsActive, 0)),
                context.Set<WmsItemBarcodeTypeDesc>().Where(d => d.LangCode == Lang).Select(d => new NameRow(d.BarcodeTypeCode, d.BarcodeTypeDescription)),
                cancellationToken);

            return new WmsItemFormOptions(
                itemTypes,
                dimTypes,
                units,
                taxGroups,
                languages,
                barcodeTypes,
                colors,
                sizes,
                await GetPriceTypesAsync(cancellationToken),
                currencies,
                await GetAttributeTypesAsync(companyId, cancellationToken),
                await GetHierarchyLevelsAsync(companyId, cancellationToken),
                await context.Set<WmsItemSimilarityType>().AsNoTracking()
                    .Where(t => t.CompanyId == companyId)
                    .OrderBy(t => t.SortOrder)
                    .ThenBy(t => t.SimilarityTypeDescription)
                    .Select(t => new WmsSimilarityTypeOption(t.SimilarityTypeCode, t.SimilarityTypeDescription, t.SortOrder, t.IsActive))
                    .ToListAsync(cancellationToken));
        }

        /// <summary>İlk açılışta varsayılan fiyat ve benzerlik tipleri; aynı anda açılan iki ekran çakışırsa öbürünün yazdığı kullanılır.</summary>
        private async Task EnsureDefaultsAsync(Guid companyId, Guid userId, CancellationToken ct)
        {
            try
            {
                await WmsItemDefaults.EnsureAsync(context, WmsItemWrite.Stamp(companyId, userId), ct);
            }
            catch (DbUpdateException)
            {
                context.ChangeTracker.Clear();
            }
        }

        private sealed record CodeRow(string Code, bool IsActive, int SortOrder);
        private sealed record NameRow(string Code, string Name);

        private static async Task<List<WmsCodeOption>> CodeOptionsAsync(IQueryable<CodeRow> codes, IQueryable<NameRow> names, CancellationToken ct)
        {
            var nameMap = (await names.AsNoTracking().ToListAsync(ct))
                .GroupBy(n => n.Code, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => g.First().Name, StringComparer.OrdinalIgnoreCase);

            return (await codes.AsNoTracking().ToListAsync(ct))
                .OrderBy(c => c.SortOrder)
                .ThenBy(c => nameMap.GetValueOrDefault(c.Code) ?? c.Code, StringComparer.CurrentCultureIgnoreCase)
                .Select(c => new WmsCodeOption(c.Code, nameMap.GetValueOrDefault(c.Code), c.IsActive))
                .ToList();
        }

        private async Task<List<WmsPriceTypeOption>> GetPriceTypesAsync(CancellationToken ct)
        {
            var names = await context.Set<WmsBasePriceDesc>().AsNoTracking()
                .Where(d => d.LangCode == Lang)
                .ToDictionaryAsync(d => d.BasePriceCode, d => d.BasePriceDescription, StringComparer.OrdinalIgnoreCase, ct);

            return (await context.Set<WmsBasePrice>().AsNoTracking().OrderBy(p => p.BasePriceCode).ToListAsync(ct))
                .Select(p => new WmsPriceTypeOption(p.BasePriceCode, names.GetValueOrDefault(p.BasePriceCode), p.CurrencyCode, p.IsVatIncluded, p.IsActive))
                .ToList();
        }

        private async Task<List<WmsAttributeTypeOption>> GetAttributeTypesAsync(Guid companyId, CancellationToken ct)
        {
            var types = await context.Set<WmsItemAttributeType>().AsNoTracking()
                .Where(t => t.CompanyId == companyId && t.IsActive)
                .OrderBy(t => t.SortOrder)
                .ToListAsync(ct);
            if (types.Count == 0)
                return [];

            var typeNames = await context.Set<WmsItemAttributeTypeDesc>().AsNoTracking()
                .Where(d => d.CompanyId == companyId && d.LangCode == Lang)
                .ToDictionaryAsync(d => d.AttributeTypeCode, d => d.AttributeTypeDescription, StringComparer.OrdinalIgnoreCase, ct);
            var values = await context.Set<WmsItemAttribute>().AsNoTracking()
                .Where(v => v.CompanyId == companyId)
                .ToListAsync(ct);
            var valueNames = await context.Set<WmsItemAttributeDesc>().AsNoTracking()
                .Where(d => d.CompanyId == companyId && d.LangCode == Lang)
                .Select(d => new { d.AttributeTypeCode, d.AttributeCode, d.AttributeDescription })
                .ToListAsync(ct);

            return types.Select(t => new WmsAttributeTypeOption(
                    t.AttributeTypeCode,
                    typeNames.GetValueOrDefault(t.AttributeTypeCode),
                    t.IsRequired,
                    values
                        .Where(v => string.Equals(v.AttributeTypeCode, t.AttributeTypeCode, StringComparison.OrdinalIgnoreCase))
                        .Select(v => new WmsCodeOption(
                            v.AttributeCode,
                            valueNames.FirstOrDefault(n => string.Equals(n.AttributeTypeCode, v.AttributeTypeCode, StringComparison.OrdinalIgnoreCase)
                                && string.Equals(n.AttributeCode, v.AttributeCode, StringComparison.OrdinalIgnoreCase))?.AttributeDescription,
                            v.IsActive))
                        .OrderBy(v => v.Description ?? v.Code, StringComparer.CurrentCultureIgnoreCase)
                        .ToList()))
                .ToList();
        }

        /// <summary>1..10 bütün seviyeler; adı verilmemiş seviye "N. Seviye" adıyla, IsNamed=false döner.</summary>
        private async Task<List<WmsHierarchyLevelOption>> GetHierarchyLevelsAsync(Guid companyId, CancellationToken ct)
        {
            var levelNames = await WmsItemHierarchy.GetLevelNamesAsync(context, companyId, ct);
            var values = await context.Set<WmsProductHierarchyLevel>().AsNoTracking()
                .Where(l => l.CompanyId == companyId)
                .Select(l => new { l.ProductHierarchyLevelCode, l.LevelNumber, l.IsActive })
                .ToListAsync(ct);
            var valueNames = await context.Set<WmsProductHierarchyLevelDesc>().AsNoTracking()
                .Where(d => d.CompanyId == companyId && d.LangCode == Lang)
                .ToDictionaryAsync(d => d.ProductHierarchyLevelCode, d => d.ProductHierarchyLevelDescription, ct);

            return Enumerable.Range(1, WmsItemHierarchy.MaxLevel)
                .Select(level => new WmsHierarchyLevelOption(
                    level,
                    WmsItemHierarchy.LevelLabel(levelNames, level),
                    levelNames.ContainsKey(level),
                    values
                        .Where(v => v.LevelNumber == level)
                        .Select(v => new WmsHierarchyValueOption(v.ProductHierarchyLevelCode, valueNames.GetValueOrDefault(v.ProductHierarchyLevelCode), v.IsActive))
                        .OrderBy(v => v.Description ?? v.Code.ToString(), StringComparer.CurrentCultureIgnoreCase)
                        .ToList()))
                .ToList();
        }

        // ══════════════════════════════════════════════════════════════
        // Fiyat tipleri
        // ══════════════════════════════════════════════════════════════

        /// <inheritdoc />
        public async Task<WmsPriceTypeOption> SavePriceTypeAsync(WmsPriceTypeSaveRequest request, Guid userId, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(request);
            var code = WmsItemWrite.RequireDefinitionCode(request.BasePriceCode);
            var description = WmsItemWrite.Clean(request.Description, PriceTypeDescriptionMaxLength) ?? throw WmsErrors.ItemDefinitionNameRequired;
            var currencyCode = WmsItemWrite.Clean(request.CurrencyCode, 10)?.ToUpperInvariant() ?? WmsItemDefaults.DefaultCurrency;
            var stamp = WmsItemWrite.Stamp(request.CompanyId, userId);

            await WmsItemWrite.InTransactionAsync(context, async ct =>
            {
                if (!await context.Set<WmsCurrency>().AnyAsync(c => c.CurrencyCode == currencyCode, ct))
                    throw WmsErrors.ItemPriceCurrencyNotFound;

                var otherNames = await context.Set<WmsBasePriceDesc>().AsNoTracking()
                    .Where(d => d.LangCode == Lang && d.BasePriceCode != code)
                    .Select(d => d.BasePriceDescription)
                    .ToListAsync(ct);
                if (otherNames.Any(n => WmsItemWrite.SameText(n, description)))
                    throw WmsErrors.ItemDefinitionNameExists(description);

                var priceType = await context.Set<WmsBasePrice>().FirstOrDefaultAsync(p => p.BasePriceCode == code, ct);
                if (priceType is null)
                {
                    priceType = new WmsBasePrice
                    {
                        Id = Guid.NewGuid(),
                        BasePriceCode = code,
                        CreatedUserId = userId,
                        CreatedDate = stamp.Now
                    };
                    context.Set<WmsBasePrice>().Add(priceType);
                }

                priceType.CurrencyCode = currencyCode;
                priceType.IsVatIncluded = request.IsVatIncluded;
                priceType.IsActive = request.IsActive;
                priceType.LastUpdatedUserId = userId;
                priceType.UpdatedDate = stamp.Now;
                await context.SaveChangesAsync(ct);

                var name = await context.Set<WmsBasePriceDesc>().FirstOrDefaultAsync(d => d.BasePriceCode == code && d.LangCode == Lang, ct);
                if (name is null)
                {
                    context.Set<WmsBasePriceDesc>().Add(new WmsBasePriceDesc
                    {
                        Id = Guid.NewGuid(),
                        BasePriceCode = code,
                        LangCode = Lang,
                        BasePriceDescription = description,
                        CreatedUserId = userId,
                        LastUpdatedUserId = userId,
                        CreatedDate = stamp.Now,
                        UpdatedDate = stamp.Now
                    });
                }
                else
                {
                    name.BasePriceDescription = description;
                    name.LastUpdatedUserId = userId;
                    name.UpdatedDate = stamp.Now;
                }
            }, cancellationToken);

            return new WmsPriceTypeOption(code, description, currencyCode, request.IsVatIncluded, request.IsActive);
        }

        // ══════════════════════════════════════════════════════════════
        // Hiyerarşi
        // ══════════════════════════════════════════════════════════════

        /// <inheritdoc />
        public async Task SaveHierarchyLevelNameAsync(WmsHierarchyLevelNameSaveRequest request, Guid userId, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(request);
            var level = RequireLevel(request.LevelNumber);
            var name = WmsItemWrite.Clean(request.LevelName, WmsItemHierarchy.LevelNameMaxLength) ?? throw WmsErrors.ItemDefinitionNameRequired;

            var names = context.Set<WmsProductHierarchyLevelName>();
            var levelNames = await WmsItemHierarchy.GetLevelNamesAsync(context, request.CompanyId, cancellationToken);
            // Seviyeler boşluksuz adlandırılır: 3. seviye, 2. seviyenin adı varken açılır.
            if (level > 1 && !levelNames.ContainsKey(level - 1))
                throw WmsErrors.ItemHierarchyLevelGap(level - 1);
            if (levelNames.Any(n => n.Key != level && WmsItemWrite.SameText(n.Value, name)))
                throw WmsErrors.ItemDefinitionNameExists(name);

            var now = DateTime.UtcNow;
            var existing = await names.FirstOrDefaultAsync(n => n.CompanyId == request.CompanyId && n.LevelNumber == level && n.LangCode == Lang, cancellationToken);
            if (existing is null)
            {
                names.Add(new WmsProductHierarchyLevelName
                {
                    Id = Guid.NewGuid(),
                    CompanyId = request.CompanyId,
                    LevelNumber = (byte)level,
                    LangCode = Lang,
                    LevelName = name,
                    CreatedUserId = userId,
                    LastUpdatedUserId = userId,
                    CreatedDate = now,
                    UpdatedDate = now
                });
            }
            else
            {
                existing.LevelName = name;
                existing.LastUpdatedUserId = userId;
                existing.UpdatedDate = now;
            }

            await context.SaveChangesAsync(cancellationToken);
        }

        /// <inheritdoc />
        public async Task<WmsHierarchyValueOption> SaveHierarchyValueAsync(WmsHierarchyValueSaveRequest request, Guid userId, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(request);
            var level = RequireLevel(request.LevelNumber);
            var description = WmsItemWrite.Clean(request.Description, WmsItemHierarchy.DescriptionMaxLength) ?? throw WmsErrors.ItemDefinitionNameRequired;
            var stamp = WmsItemWrite.Stamp(request.CompanyId, userId);
            var code = 0;

            await WmsItemWrite.InTransactionAsync(context, async ct =>
            {
                var levelNames = await WmsItemHierarchy.GetLevelNamesAsync(context, request.CompanyId, ct);
                if (!levelNames.ContainsKey(level))
                    throw WmsErrors.ItemHierarchyLevelUnnamed(level);
                if (await WmsItemHierarchy.FindValueByNameAsync(context, request.CompanyId, level, description, request.Code, ct) is not null)
                    throw WmsErrors.ItemDefinitionNameExists(description);

                if (request.Code is not { } existingCode)
                {
                    code = await WmsItemHierarchy.CreateValueAsync(context, stamp, level, description, ct);
                    if (!request.IsActive)
                        (await context.Set<WmsProductHierarchyLevel>().FirstAsync(l => l.CompanyId == request.CompanyId && l.ProductHierarchyLevelCode == code, ct)).IsActive = false;
                    return;
                }

                var value = await context.Set<WmsProductHierarchyLevel>()
                    .FirstOrDefaultAsync(l => l.CompanyId == request.CompanyId && l.ProductHierarchyLevelCode == existingCode && l.LevelNumber == level, ct)
                    ?? throw WmsErrors.ItemHierarchyValueNotFound;
                value.IsActive = request.IsActive;
                value.LastUpdatedUserId = userId;
                value.UpdatedDate = stamp.Now;

                var name = await context.Set<WmsProductHierarchyLevelDesc>()
                    .FirstOrDefaultAsync(d => d.CompanyId == request.CompanyId && d.ProductHierarchyLevelCode == existingCode && d.LangCode == Lang, ct);
                if (name is null)
                {
                    context.Set<WmsProductHierarchyLevelDesc>().Add(new WmsProductHierarchyLevelDesc
                    {
                        Id = Guid.NewGuid(),
                        CompanyId = request.CompanyId,
                        ProductHierarchyLevelCode = existingCode,
                        LangCode = Lang,
                        ProductHierarchyLevelDescription = description,
                        CreatedUserId = userId,
                        LastUpdatedUserId = userId,
                        CreatedDate = stamp.Now,
                        UpdatedDate = stamp.Now
                    });
                }
                else
                {
                    name.ProductHierarchyLevelDescription = description;
                    name.LastUpdatedUserId = userId;
                    name.UpdatedDate = stamp.Now;
                }
                code = existingCode;
            }, cancellationToken);

            return new WmsHierarchyValueOption(code, description, request.IsActive);
        }

        private static int RequireLevel(int levelNumber) =>
            levelNumber is >= 1 and <= WmsItemHierarchy.MaxLevel ? levelNumber : throw WmsErrors.ItemHierarchyLevelInvalid;
    }
}
