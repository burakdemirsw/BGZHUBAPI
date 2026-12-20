using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Wms.Domain.Entities;
using Wms.Domain.Exceptions;
using Wms.Persistance.Concretes.Services.ItemImport;
using Wms.Persistance.Context;

namespace Wms.Persistance.Concretes.Services.Items
{
    /// <summary>
    /// Ürün hiyerarşisi (Nebim dfProductHierarchyLevelNames / cdProductHierarchyLevel / dfProductHierarchy): seviye adları (1 Ana Grup,
    /// 2 Alt Grup ...), seviyelerin değerleri ve değerlerin birleşimi olan dal. Ürün yalnız dala bağlanır (Items.ProductHierarchyId).
    /// Değer kodu şirkette tekildir (bütün seviyelerde); yeni kod ve yeni dal numarası en büyüğün bir fazlasıdır.
    /// </summary>
    internal static class WmsItemHierarchy
    {
        public const int MaxLevel = 10;
        public const int DescriptionMaxLength = 100;
        public const int LevelNameMaxLength = 50;

        public static async Task<Dictionary<int, string>> GetLevelNamesAsync(WmsDbContext context, Guid companyId, CancellationToken ct) =>
            (await context.Set<WmsProductHierarchyLevelName>().AsNoTracking()
                .Where(n => n.CompanyId == companyId && n.LangCode == WmsItemWrite.Lang)
                .Select(n => new { n.LevelNumber, n.LevelName })
                .ToListAsync(ct))
            .GroupBy(n => (int)n.LevelNumber)
            .ToDictionary(g => g.Key, g => g.First().LevelName);

        public static string LevelLabel(IReadOnlyDictionary<int, string> names, int levelNumber) =>
            names.TryGetValue(levelNumber, out var name) ? name : $"{levelNumber}. Seviye";

        public static int?[] GetCodes(WmsProductHierarchy branch) =>
        [
            branch.ProductHierarchyLevelCode01, branch.ProductHierarchyLevelCode02, branch.ProductHierarchyLevelCode03,
            branch.ProductHierarchyLevelCode04, branch.ProductHierarchyLevelCode05, branch.ProductHierarchyLevelCode06,
            branch.ProductHierarchyLevelCode07, branch.ProductHierarchyLevelCode08, branch.ProductHierarchyLevelCode09,
            branch.ProductHierarchyLevelCode10
        ];

        /// <summary>Seviyedeki değeri döner: kod verilmişse o seviyede aranır, ad verilmişse aynı adlı değer kullanılır ya da açılır.</summary>
        public static async Task<int> FindOrCreateValueAsync(WmsDbContext context, WmsCatalogStamp stamp, int levelNumber, int? code,
            string? newDescription, CancellationToken ct)
        {
            if (code is { } existingCode)
            {
                var isAtLevel = await context.Set<WmsProductHierarchyLevel>()
                    .AnyAsync(l => l.CompanyId == stamp.CompanyId && l.ProductHierarchyLevelCode == existingCode && l.LevelNumber == levelNumber, ct);
                return isAtLevel ? existingCode : throw WmsErrors.ItemHierarchyInvalid($"{levelNumber}. seviyede seçilen değer bu seviyeye ait değil.");
            }

            var description = WmsItemWrite.Clean(newDescription, DescriptionMaxLength)
                ?? throw WmsErrors.ItemHierarchyInvalid($"{levelNumber}. seviyede değer seçin ya da yeni değerin adını yazın.");

            var sameName = await FindValueByNameAsync(context, stamp.CompanyId, levelNumber, description, null, ct);
            return sameName ?? await CreateValueAsync(context, stamp, levelNumber, description, ct);
        }

        public static async Task<int?> FindValueByNameAsync(WmsDbContext context, Guid companyId, int levelNumber, string description,
            int? exceptCode, CancellationToken ct)
        {
            var levelCodes = context.Set<WmsProductHierarchyLevel>()
                .Where(l => l.CompanyId == companyId && l.LevelNumber == levelNumber)
                .Select(l => l.ProductHierarchyLevelCode);

            var rows = await context.Set<WmsProductHierarchyLevelDesc>().AsNoTracking()
                .Where(d => d.CompanyId == companyId && d.LangCode == WmsItemWrite.Lang && levelCodes.Contains(d.ProductHierarchyLevelCode))
                .Select(d => new { d.ProductHierarchyLevelCode, d.ProductHierarchyLevelDescription })
                .ToListAsync(ct);

            return rows
                .Where(r => r.ProductHierarchyLevelCode != exceptCode && WmsItemWrite.SameText(r.ProductHierarchyLevelDescription, description))
                .Select(r => (int?)r.ProductHierarchyLevelCode)
                .FirstOrDefault();
        }

        public static async Task<int> CreateValueAsync(WmsDbContext context, WmsCatalogStamp stamp, int levelNumber, string description, CancellationToken ct)
        {
            var code = (await context.Set<WmsProductHierarchyLevel>()
                .Where(l => l.CompanyId == stamp.CompanyId)
                .MaxAsync(l => (int?)l.ProductHierarchyLevelCode, ct) ?? 0) + 1;

            context.Set<WmsProductHierarchyLevel>().Add(new WmsProductHierarchyLevel
            {
                Id = Guid.NewGuid(),
                CompanyId = stamp.CompanyId,
                ProductHierarchyLevelCode = code,
                LevelNumber = (byte)levelNumber,
                IsActive = true,
                CreatedUserId = stamp.UserId,
                LastUpdatedUserId = stamp.UserId,
                CreatedDate = stamp.Now,
                UpdatedDate = stamp.Now
            });
            // Açıklama değere FK verir: değer önce yazılır.
            await context.SaveChangesAsync(ct);

            context.Set<WmsProductHierarchyLevelDesc>().Add(new WmsProductHierarchyLevelDesc
            {
                Id = Guid.NewGuid(),
                CompanyId = stamp.CompanyId,
                ProductHierarchyLevelCode = code,
                LangCode = WmsItemWrite.Lang,
                ProductHierarchyLevelDescription = description,
                CreatedUserId = stamp.UserId,
                LastUpdatedUserId = stamp.UserId,
                CreatedDate = stamp.Now,
                UpdatedDate = stamp.Now
            });
            await context.SaveChangesAsync(ct);
            return code;
        }

        /// <summary>Değerlerin birleşimi olan dalı döner; yoksa açar. Verilmeyen alt seviyeler boştur.</summary>
        public static async Task<int> FindOrCreateBranchAsync(WmsDbContext context, WmsCatalogStamp stamp, IReadOnlyList<int> codes, CancellationToken ct)
        {
            int? Code(int index) => index < codes.Count ? codes[index] : null;
            var c1 = codes[0];
            var c2 = Code(1); var c3 = Code(2); var c4 = Code(3); var c5 = Code(4);
            var c6 = Code(5); var c7 = Code(6); var c8 = Code(7); var c9 = Code(8); var c10 = Code(9);

            var existing = await context.Set<WmsProductHierarchy>()
                .Where(h => h.CompanyId == stamp.CompanyId
                    && h.ProductHierarchyLevelCode01 == c1
                    && h.ProductHierarchyLevelCode02 == c2 && h.ProductHierarchyLevelCode03 == c3
                    && h.ProductHierarchyLevelCode04 == c4 && h.ProductHierarchyLevelCode05 == c5
                    && h.ProductHierarchyLevelCode06 == c6 && h.ProductHierarchyLevelCode07 == c7
                    && h.ProductHierarchyLevelCode08 == c8 && h.ProductHierarchyLevelCode09 == c9
                    && h.ProductHierarchyLevelCode10 == c10)
                .Select(h => (int?)h.ProductHierarchyId)
                .FirstOrDefaultAsync(ct);
            if (existing is { } id)
                return id;

            var newId = (await context.Set<WmsProductHierarchy>()
                .Where(h => h.CompanyId == stamp.CompanyId)
                .MaxAsync(h => (int?)h.ProductHierarchyId, ct) ?? 0) + 1;

            context.Set<WmsProductHierarchy>().Add(new WmsProductHierarchy
            {
                Id = Guid.NewGuid(),
                CompanyId = stamp.CompanyId,
                ProductHierarchyId = newId,
                ProductHierarchyLevelCode01 = c1,
                ProductHierarchyLevelCode02 = c2,
                ProductHierarchyLevelCode03 = c3,
                ProductHierarchyLevelCode04 = c4,
                ProductHierarchyLevelCode05 = c5,
                ProductHierarchyLevelCode06 = c6,
                ProductHierarchyLevelCode07 = c7,
                ProductHierarchyLevelCode08 = c8,
                ProductHierarchyLevelCode09 = c9,
                ProductHierarchyLevelCode10 = c10,
                IsActive = true,
                CreatedUserId = stamp.UserId,
                LastUpdatedUserId = stamp.UserId,
                CreatedDate = stamp.Now,
                UpdatedDate = stamp.Now
            });
            await context.SaveChangesAsync(ct);
            return newId;
        }
    }
}
