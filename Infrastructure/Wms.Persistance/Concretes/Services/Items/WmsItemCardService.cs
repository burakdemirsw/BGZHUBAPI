using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Wms.Application.DTOs.Item;
using Wms.Application.Services;
using Wms.Domain.Entities;
using Wms.Domain.Enums;
using Wms.Domain.Exceptions;
using Wms.Persistance.Concretes.Services.ItemImport;
using Wms.Persistance.Concretes.Services.Queries;
using Wms.Persistance.Context;

namespace Wms.Persistance.Concretes.Services.Items
{
    /// <inheritdoc cref="IWmsItemCardService" />
    public sealed class WmsItemCardService(WmsDbContext context) : IWmsItemCardService
    {
        private const int DescriptionMaxLength = 500;
        private const int NoteMaxLength = 2000;
        private const int AttributeNameMaxLength = 200;
        private const int AttributeCodeMaxLength = 100;
        private const int MaxSearchResults = 50;

        // ══════════════════════════════════════════════════════════════
        // Yeni ürün / arama
        // ══════════════════════════════════════════════════════════════

        /// <inheritdoc />
        public async Task<WmsItemCreatedResponse> CreateAsync(WmsItemCardSaveRequest request, Guid userId, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(request);
            var itemCode = WmsItemWrite.Clean(request.ItemCode, 100) ?? throw WmsErrors.ItemCardCodeRequired;
            var name = WmsItemWrite.Clean(request.ItemDescription, DescriptionMaxLength) ?? throw WmsErrors.ItemCardNameRequired;
            var stamp = WmsItemWrite.Stamp(request.CompanyId, userId);
            var id = Guid.NewGuid();

            await WmsItemWrite.InTransactionAsync(context, async ct =>
            {
                if (await context.Set<WmsItem>().AnyAsync(i => i.CompanyId == request.CompanyId && i.ItemCode == itemCode, ct))
                    throw WmsErrors.ItemCardCodeAlreadyExists(itemCode);
                await ValidateOptionsAsync(request, ct);

                var item = new WmsItem
                {
                    Id = id,
                    CompanyId = request.CompanyId,
                    ItemCode = itemCode,
                    CreatedUserId = userId,
                    CreatedDate = stamp.Now
                };
                ApplyCard(item, request, stamp);
                context.Set<WmsItem>().Add(item);
                // Açıklama ve varyant karta FK verir: kart önce yazılır.
                await context.SaveChangesAsync(ct);

                await UpsertDescriptionAsync(item, WmsItemWrite.Lang, name, null, stamp, ct);

                // Varyantsız ürünün tek varyantı vardır (renk ve beden boş): barkod ve fiyat ona bağlanır.
                if (request.ItemDimTypeCode == WmsItemVariantRules.NoVariant)
                    await WmsItemCatalogWriter.EnsureVariantAsync(context, stamp, itemCode, null, null, ct);
            }, cancellationToken);

            return new WmsItemCreatedResponse(id, itemCode);
        }

        /// <inheritdoc />
        public async Task<List<WmsItemPickItem>> SearchAsync(WmsItemSearchRequest request, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(request);
            var term = request.SearchTerm?.Trim();
            if (string.IsNullOrEmpty(term))
                return [];

            var take = Math.Clamp(request.Take, 1, MaxSearchResults);
            var descriptions = context.Set<WmsItemDescription>();
            var barcodes = context.Set<WmsItemBarcode>();

            var rows = await context.Set<WmsItem>().AsNoTracking()
                .Where(i => i.CompanyId == request.CompanyId
                    && (i.ItemCode.Contains(term)
                        || descriptions.Any(d => d.CompanyId == i.CompanyId && d.ItemCode == i.ItemCode && d.ItemDescription.Contains(term))
                        || barcodes.Any(b => b.CompanyId == i.CompanyId && b.ItemCode == i.ItemCode && b.Barcode.Contains(term))))
                // Kodu aranan metinle başlayan ürün öne gelir.
                .OrderByDescending(i => i.ItemCode.StartsWith(term))
                .ThenBy(i => i.ItemCode)
                .Take(take)
                .Select(i => new
                {
                    i.Id,
                    i.ItemCode,
                    Description = descriptions
                        .Where(d => d.CompanyId == i.CompanyId && d.ItemCode == i.ItemCode && d.LangCode == WmsItemWrite.Lang)
                        .Select(d => d.ItemDescription)
                        .FirstOrDefault()
                })
                .ToListAsync(cancellationToken);

            var images = await context.GetImagesAsync(request.CompanyId, rows.Select(r => r.ItemCode).ToList(), cancellationToken);
            return rows.Select(r => new WmsItemPickItem(
                    r.Id,
                    r.ItemCode,
                    r.Description,
                    WmsItemImageLookup.FindCardImageUrl(images.Where(m => m.ItemCode == r.ItemCode))))
                .ToList();
        }

        // ══════════════════════════════════════════════════════════════
        // Kart
        // ══════════════════════════════════════════════════════════════

        /// <inheritdoc />
        public async Task UpdateCardAsync(Guid id, WmsItemCardSaveRequest request, Guid userId, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(request);
            var name = WmsItemWrite.Clean(request.ItemDescription, DescriptionMaxLength) ?? throw WmsErrors.ItemCardNameRequired;

            await WmsItemWrite.InTransactionAsync(context, async ct =>
            {
                var item = await WmsItemWrite.LoadItemAsync(context, id, ct);
                var stamp = WmsItemWrite.Stamp(item.CompanyId, userId);
                await ValidateOptionsAsync(request with { CompanyId = item.CompanyId }, ct);

                var isNewNoVariant = false;
                if (request.ItemDimTypeCode != item.ItemDimTypeCode && request.ItemDimTypeCode is { } newDimType)
                {
                    // Varyantları yeni tipe uymuyorsa tip değişmez (ör. bedenli varyantı olan ürün "Renk" yapılamaz).
                    var variants = await context.Set<WmsItemVariant>().AsNoTracking()
                        .Where(v => v.CompanyId == item.CompanyId && v.ItemCode == item.ItemCode)
                        .Select(v => new { v.ColorCode, v.ItemDim1Code })
                        .ToListAsync(ct);
                    if (variants.Any(v => !WmsItemVariantRules.Fits(newDimType, v.ColorCode, v.ItemDim1Code)))
                        throw WmsErrors.ItemCardDimTypeLocked;
                    isNewNoVariant = newDimType == WmsItemVariantRules.NoVariant && variants.Count == 0;
                }

                ApplyCard(item, request, stamp);
                await UpsertDescriptionAsync(item, WmsItemWrite.Lang, name, null, stamp, ct, keepLongDescription: true);
                if (isNewNoVariant)
                    await WmsItemCatalogWriter.EnsureVariantAsync(context, stamp, item.ItemCode, null, null, ct);
            }, cancellationToken);
        }

        private static void ApplyCard(WmsItem item, WmsItemCardSaveRequest request, WmsCatalogStamp stamp)
        {
            item.ItemTypeCode = request.ItemTypeCode;
            item.ItemDimTypeCode = request.ItemDimTypeCode;
            item.UnitOfMeasureCode1 = WmsItemWrite.Clean(request.UnitOfMeasureCode1, 10);
            item.ItemTaxGrCode = WmsItemWrite.Clean(request.ItemTaxGrCode, 10);
            item.UsePOS = request.UsePOS;
            item.UseStore = request.UseStore;
            item.UseInternet = request.UseInternet;
            item.UseSerialNumber = request.UseSerialNumber;
            item.UseBatch = request.UseBatch;
            item.IsActive = request.IsActive;
            item.LastUpdatedUserId = stamp.UserId;
            item.UpdatedDate = stamp.Now;
        }

        /// <summary>Seçim listesinden gelen kodların tanımlı olduğunu denetler (tip, varyant tipi, birim, KDV grubu).</summary>
        private async Task ValidateOptionsAsync(WmsItemCardSaveRequest request, CancellationToken ct)
        {
            if (!await context.Set<WmsItemType>().AnyAsync(t => t.ItemTypeCode == request.ItemTypeCode, ct))
                throw WmsErrors.ItemCardInvalidOption("ürün tipi");

            if (request.ItemDimTypeCode is { } dimType && !await context.Set<WmsItemDimType>().AnyAsync(t => t.ItemDimTypeCode == dimType, ct))
                throw WmsErrors.ItemCardInvalidOption("varyant tipi");

            var unit = WmsItemWrite.Clean(request.UnitOfMeasureCode1, 10);
            if (unit is not null && !await context.Set<WmsUnitOfMeasure>().AnyAsync(u => u.CompanyId == request.CompanyId && u.UnitOfMeasureCode == unit, ct))
                throw WmsErrors.ItemCardInvalidOption("birim");

            var taxGroup = WmsItemWrite.Clean(request.ItemTaxGrCode, 10);
            if (taxGroup is not null && !await context.Set<WmsItemTaxGr>().AnyAsync(t => t.CompanyId == request.CompanyId && t.ItemTaxGrCode == taxGroup, ct))
                throw WmsErrors.ItemCardInvalidOption("KDV grubu");
        }

        // ══════════════════════════════════════════════════════════════
        // Açıklamalar
        // ══════════════════════════════════════════════════════════════

        /// <inheritdoc />
        public async Task SaveDescriptionAsync(Guid id, WmsItemDescriptionSaveRequest request, Guid userId, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(request);
            var text = WmsItemWrite.Clean(request.ItemDescription, DescriptionMaxLength) ?? throw WmsErrors.ItemDescriptionTextRequired;
            var langCode = WmsItemWrite.Clean(request.LangCode, 10)?.ToUpperInvariant() ?? throw WmsErrors.ItemCardInvalidOption("dil");

            var item = await WmsItemWrite.LoadItemAsync(context, id, cancellationToken);
            if (!await context.Set<WmsDataLanguage>().AnyAsync(l => l.DataLanguageCode == langCode, cancellationToken))
                throw WmsErrors.ItemCardInvalidOption("dil");

            var stamp = WmsItemWrite.Stamp(item.CompanyId, userId);
            await UpsertDescriptionAsync(item, langCode, text, WmsItemWrite.Clean(request.LongDescription, 4000), stamp, cancellationToken);
            item.LastUpdatedUserId = userId;
            item.UpdatedDate = stamp.Now;
            await context.SaveChangesAsync(cancellationToken);
        }

        /// <inheritdoc />
        public async Task DeleteDescriptionAsync(Guid id, WmsItemDescriptionDeleteRequest request, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(request);
            var langCode = request.LangCode?.Trim().ToUpperInvariant();
            if (string.Equals(langCode, WmsItemWrite.Lang, StringComparison.OrdinalIgnoreCase))
                throw WmsErrors.ItemDescriptionRequiredLanguage;

            var item = await WmsItemWrite.LoadItemAsync(context, id, cancellationToken);
            var description = await context.Set<WmsItemDescription>()
                .FirstOrDefaultAsync(d => d.CompanyId == item.CompanyId && d.ItemCode == item.ItemCode && d.LangCode == langCode, cancellationToken)
                ?? throw WmsErrors.ItemRecordNotInItem;

            context.Set<WmsItemDescription>().Remove(description);
            await context.SaveChangesAsync(cancellationToken);
        }

        private async Task UpsertDescriptionAsync(WmsItem item, string langCode, string text, string? longDescription, WmsCatalogStamp stamp,
            CancellationToken ct, bool keepLongDescription = false)
        {
            var descriptions = context.Set<WmsItemDescription>();
            var existing = await descriptions
                .FirstOrDefaultAsync(d => d.CompanyId == item.CompanyId && d.ItemCode == item.ItemCode && d.LangCode == langCode, ct);
            if (existing is null)
            {
                descriptions.Add(new WmsItemDescription
                {
                    Id = Guid.NewGuid(),
                    CompanyId = item.CompanyId,
                    ItemCode = item.ItemCode,
                    LangCode = langCode,
                    ItemDescription = text,
                    LongDescription = longDescription,
                    CreatedUserId = stamp.UserId,
                    LastUpdatedUserId = stamp.UserId,
                    CreatedDate = stamp.Now,
                    UpdatedDate = stamp.Now
                });
                return;
            }

            existing.ItemDescription = text;
            if (!keepLongDescription)
                existing.LongDescription = longDescription;
            existing.LastUpdatedUserId = stamp.UserId;
            existing.UpdatedDate = stamp.Now;
        }

        // ══════════════════════════════════════════════════════════════
        // Notlar
        // ══════════════════════════════════════════════════════════════

        /// <inheritdoc />
        public async Task AddNoteAsync(Guid id, WmsItemNoteSaveRequest request, Guid userId, CancellationToken cancellationToken = default)
        {
            var text = WmsItemWrite.Clean(request?.Note, NoteMaxLength) ?? throw WmsErrors.ItemNoteRequired;

            await WmsItemWrite.InTransactionAsync(context, async ct =>
            {
                var item = await WmsItemWrite.LoadItemAsync(context, id, ct);
                var stamp = WmsItemWrite.Stamp(item.CompanyId, userId);
                var lineNumber = (await context.Set<WmsItemNote>()
                    .Where(n => n.CompanyId == item.CompanyId && n.ItemCode == item.ItemCode)
                    .MaxAsync(n => (int?)n.LineNumber, ct) ?? 0) + 1;

                context.Set<WmsItemNote>().Add(new WmsItemNote
                {
                    Id = Guid.NewGuid(),
                    CompanyId = item.CompanyId,
                    ItemCode = item.ItemCode,
                    LineNumber = lineNumber,
                    Note = text,
                    CreatedUserId = userId,
                    LastUpdatedUserId = userId,
                    CreatedDate = stamp.Now,
                    UpdatedDate = stamp.Now
                });
            }, cancellationToken);
        }

        /// <inheritdoc />
        public async Task UpdateNoteAsync(Guid id, Guid noteId, WmsItemNoteSaveRequest request, Guid userId, CancellationToken cancellationToken = default)
        {
            var text = WmsItemWrite.Clean(request?.Note, NoteMaxLength) ?? throw WmsErrors.ItemNoteRequired;
            var note = await FindNoteAsync(id, noteId, cancellationToken);
            note.Note = text;
            note.LastUpdatedUserId = userId;
            note.UpdatedDate = DateTime.UtcNow;
            await context.SaveChangesAsync(cancellationToken);
        }

        /// <inheritdoc />
        public async Task DeleteNoteAsync(Guid id, Guid noteId, CancellationToken cancellationToken = default)
        {
            var note = await FindNoteAsync(id, noteId, cancellationToken);
            context.Set<WmsItemNote>().Remove(note);
            await context.SaveChangesAsync(cancellationToken);
        }

        private async Task<WmsItemNote> FindNoteAsync(Guid id, Guid noteId, CancellationToken ct)
        {
            var item = await WmsItemWrite.LoadItemAsync(context, id, ct);
            return await context.Set<WmsItemNote>()
                .FirstOrDefaultAsync(n => n.Id == noteId && n.CompanyId == item.CompanyId && n.ItemCode == item.ItemCode, ct)
                ?? throw WmsErrors.ItemRecordNotInItem;
        }

        // ══════════════════════════════════════════════════════════════
        // Özellikler
        // ══════════════════════════════════════════════════════════════

        /// <inheritdoc />
        public async Task SaveAttributeAsync(Guid id, WmsItemAttributeSaveRequest request, Guid userId, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(request);

            await WmsItemWrite.InTransactionAsync(context, async ct =>
            {
                var item = await WmsItemWrite.LoadItemAsync(context, id, ct);
                var stamp = WmsItemWrite.Stamp(item.CompanyId, userId);
                var typeCode = await FindOrCreateAttributeTypeAsync(stamp, request.AttributeTypeCode, request.AttributeTypeDescription, ct);
                var valueCode = await FindOrCreateAttributeValueAsync(stamp, typeCode, request.AttributeCode, request.AttributeDescription, ct);

                // Ürünün her özellik tipinde tek değeri vardır: varsa değiştirilir.
                var assignments = context.Set<WmsItemAttributeAssignment>();
                var existing = await assignments.FirstOrDefaultAsync(a =>
                    a.CompanyId == item.CompanyId && a.ItemCode == item.ItemCode && a.AttributeTypeCode == typeCode, ct);
                if (existing is null)
                {
                    assignments.Add(new WmsItemAttributeAssignment
                    {
                        Id = Guid.NewGuid(),
                        CompanyId = item.CompanyId,
                        ItemCode = item.ItemCode,
                        AttributeTypeCode = typeCode,
                        AttributeCode = valueCode,
                        CreatedUserId = userId,
                        LastUpdatedUserId = userId,
                        CreatedDate = stamp.Now,
                        UpdatedDate = stamp.Now
                    });
                }
                else
                {
                    existing.AttributeCode = valueCode;
                    existing.LastUpdatedUserId = userId;
                    existing.UpdatedDate = stamp.Now;
                }
            }, cancellationToken);
        }

        /// <inheritdoc />
        public async Task DeleteAttributeAsync(Guid id, WmsItemAttributeDeleteRequest request, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(request);
            var item = await WmsItemWrite.LoadItemAsync(context, id, cancellationToken);
            var typeCode = request.AttributeTypeCode?.Trim();
            var assignment = await context.Set<WmsItemAttributeAssignment>()
                .FirstOrDefaultAsync(a => a.CompanyId == item.CompanyId && a.ItemCode == item.ItemCode && a.AttributeTypeCode == typeCode, cancellationToken)
                ?? throw WmsErrors.ItemRecordNotInItem;

            context.Set<WmsItemAttributeAssignment>().Remove(assignment);
            await context.SaveChangesAsync(cancellationToken);
        }

        /// <summary>Kod verilmişse tipi döner; ad verilmişse aynı adlı tipi kullanır ya da açar.</summary>
        private async Task<string> FindOrCreateAttributeTypeAsync(WmsCatalogStamp stamp, string? code, string? description, CancellationToken ct)
        {
            var types = context.Set<WmsItemAttributeType>();
            var typeCode = WmsItemWrite.Clean(code, WmsItemWrite.CodeMaxLength);
            if (typeCode is not null)
            {
                return await types.AnyAsync(t => t.CompanyId == stamp.CompanyId && t.AttributeTypeCode == typeCode, ct)
                    ? typeCode
                    : throw WmsErrors.ItemCardInvalidOption("özellik tipi");
            }

            var name = WmsItemWrite.Clean(description, AttributeNameMaxLength) ?? throw WmsErrors.ItemAttributeTypeRequired;
            var descriptions = await context.Set<WmsItemAttributeTypeDesc>().AsNoTracking()
                .Where(d => d.CompanyId == stamp.CompanyId && d.LangCode == WmsItemWrite.Lang)
                .Select(d => new { d.AttributeTypeCode, d.AttributeTypeDescription })
                .ToListAsync(ct);
            var sameName = descriptions.FirstOrDefault(d => WmsItemWrite.SameText(d.AttributeTypeDescription, name));
            if (sameName is not null)
                return sameName.AttributeTypeCode;

            var usedCodes = await types.Where(t => t.CompanyId == stamp.CompanyId).Select(t => t.AttributeTypeCode).ToListAsync(ct);
            var newCode = WmsItemWrite.UniqueCodeFromName(name, usedCodes);
            var sortOrder = (await types.Where(t => t.CompanyId == stamp.CompanyId).MaxAsync(t => (int?)t.SortOrder, ct) ?? 0) + 1;

            types.Add(new WmsItemAttributeType
            {
                Id = Guid.NewGuid(),
                CompanyId = stamp.CompanyId,
                AttributeTypeCode = newCode,
                SortOrder = sortOrder,
                IsActive = true,
                CreatedUserId = stamp.UserId,
                LastUpdatedUserId = stamp.UserId,
                CreatedDate = stamp.Now,
                UpdatedDate = stamp.Now
            });
            await context.SaveChangesAsync(ct);

            context.Set<WmsItemAttributeTypeDesc>().Add(new WmsItemAttributeTypeDesc
            {
                Id = Guid.NewGuid(),
                CompanyId = stamp.CompanyId,
                AttributeTypeCode = newCode,
                LangCode = WmsItemWrite.Lang,
                AttributeTypeDescription = name,
                CreatedUserId = stamp.UserId,
                LastUpdatedUserId = stamp.UserId,
                CreatedDate = stamp.Now,
                UpdatedDate = stamp.Now
            });
            await context.SaveChangesAsync(ct);
            return newCode;
        }

        private async Task<string> FindOrCreateAttributeValueAsync(WmsCatalogStamp stamp, string typeCode, string? code, string? description, CancellationToken ct)
        {
            var values = context.Set<WmsItemAttribute>();
            var valueCode = WmsItemWrite.Clean(code, AttributeCodeMaxLength);
            if (valueCode is not null)
            {
                return await values.AnyAsync(v => v.CompanyId == stamp.CompanyId && v.AttributeTypeCode == typeCode && v.AttributeCode == valueCode, ct)
                    ? valueCode
                    : throw WmsErrors.ItemCardInvalidOption("özellik değeri");
            }

            var name = WmsItemWrite.Clean(description, AttributeNameMaxLength) ?? throw WmsErrors.ItemAttributeValueRequired;
            var descriptions = await context.Set<WmsItemAttributeDesc>().AsNoTracking()
                .Where(d => d.CompanyId == stamp.CompanyId && d.AttributeTypeCode == typeCode && d.LangCode == WmsItemWrite.Lang)
                .Select(d => new { d.AttributeCode, d.AttributeDescription })
                .ToListAsync(ct);
            var sameName = descriptions.FirstOrDefault(d => WmsItemWrite.SameText(d.AttributeDescription, name));
            if (sameName is not null)
                return sameName.AttributeCode;

            var usedCodes = await values.Where(v => v.CompanyId == stamp.CompanyId && v.AttributeTypeCode == typeCode)
                .Select(v => v.AttributeCode)
                .ToListAsync(ct);
            var newCode = WmsItemWrite.UniqueCodeFromName(name, usedCodes, AttributeCodeMaxLength);

            values.Add(new WmsItemAttribute
            {
                Id = Guid.NewGuid(),
                CompanyId = stamp.CompanyId,
                AttributeTypeCode = typeCode,
                AttributeCode = newCode,
                IsActive = true,
                CreatedUserId = stamp.UserId,
                LastUpdatedUserId = stamp.UserId,
                CreatedDate = stamp.Now,
                UpdatedDate = stamp.Now
            });
            await context.SaveChangesAsync(ct);

            context.Set<WmsItemAttributeDesc>().Add(new WmsItemAttributeDesc
            {
                Id = Guid.NewGuid(),
                CompanyId = stamp.CompanyId,
                AttributeTypeCode = typeCode,
                AttributeCode = newCode,
                LangCode = WmsItemWrite.Lang,
                AttributeDescription = name,
                CreatedUserId = stamp.UserId,
                LastUpdatedUserId = stamp.UserId,
                CreatedDate = stamp.Now,
                UpdatedDate = stamp.Now
            });
            await context.SaveChangesAsync(ct);
            return newCode;
        }

        // ══════════════════════════════════════════════════════════════
        // Hiyerarşi
        // ══════════════════════════════════════════════════════════════

        /// <inheritdoc />
        public async Task SaveHierarchyAsync(Guid id, WmsItemHierarchySaveRequest request, Guid userId, CancellationToken cancellationToken = default)
        {
            var picks = request?.Levels ?? [];
            if (picks.Count > WmsItemHierarchy.MaxLevel)
                throw WmsErrors.ItemHierarchyInvalid($"en çok {WmsItemHierarchy.MaxLevel} seviye seçilir.");

            await WmsItemWrite.InTransactionAsync(context, async ct =>
            {
                var item = await WmsItemWrite.LoadItemAsync(context, id, ct);
                var stamp = WmsItemWrite.Stamp(item.CompanyId, userId);

                int? hierarchyId = null;
                if (picks.Count > 0)
                {
                    var levelNames = await WmsItemHierarchy.GetLevelNamesAsync(context, item.CompanyId, ct);
                    var codes = new List<int>(picks.Count);
                    for (var index = 0; index < picks.Count; index++)
                    {
                        var levelNumber = index + 1;
                        if (!levelNames.ContainsKey(levelNumber))
                            throw WmsErrors.ItemHierarchyLevelUnnamed(levelNumber);

                        var pick = picks[index] ?? throw WmsErrors.ItemHierarchyInvalid($"{levelNumber}. seviye boş.");
                        codes.Add(await WmsItemHierarchy.FindOrCreateValueAsync(context, stamp, levelNumber, pick.Code, pick.NewDescription, ct));
                    }

                    hierarchyId = await WmsItemHierarchy.FindOrCreateBranchAsync(context, stamp, codes, ct);
                }

                item.ProductHierarchyId = hierarchyId;
                item.LastUpdatedUserId = userId;
                item.UpdatedDate = stamp.Now;
            }, cancellationToken);
        }
    }
}
