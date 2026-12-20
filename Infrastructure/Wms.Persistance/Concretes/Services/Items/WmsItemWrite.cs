using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Wms.Domain.Entities;
using Wms.Domain.Enums;
using Wms.Domain.Exceptions;
using Wms.Persistance.Concretes.Services.ItemImport;
using Wms.Persistance.Concretes.Services.OrderImport;
using Wms.Persistance.Context;

namespace Wms.Persistance.Concretes.Services.Items
{
    /// <summary>
    /// Ürün kartı servislerinin ortak işleri: ürünü bulma, alt kaydın ürüne ait olduğunu denetleme, tek işlemde yazma, metin ve kod
    /// temizleme. Ürün uçlarında şirket denetimini <c>WmsRecordAccessRequired</c> ürünün kimliğiyle yapar; alt kayıt kimlikleri
    /// (varyant, barkod, not ...) yalnız bu ürünün satırlarında aranır.
    /// </summary>
    internal static partial class WmsItemWrite
    {
        public const string Lang = WmsDefaults.LangCode;
        public const int CodeMaxLength = 30;

        public static async Task<WmsItem> LoadItemAsync(WmsDbContext context, Guid id, CancellationToken ct) =>
            await context.Set<WmsItem>().FirstOrDefaultAsync(i => i.Id == id, ct) ?? throw WmsErrors.WmsItemNotFound;

        public static WmsCatalogStamp Stamp(Guid companyId, Guid userId) => new(companyId, userId, DateTime.UtcNow);

        /// <summary>Türkiye'ye göre bugün (fiyatın geçerlilik tarihi deponun gününe göredir).</summary>
        public static DateOnly TurkeyToday() => DateOnly.FromDateTime(WmsTime.UtcToTurkey(DateTime.UtcNow));

        public static string? Clean(string? value, int maxLength)
        {
            var text = value?.Trim();
            return string.IsNullOrEmpty(text) ? null : text.Length <= maxLength ? text : text[..maxLength];
        }

        /// <summary>Tanım kodu: büyük harf, harf / rakam / alt çizgi, en çok 30 karakter. Geçersizse hata.</summary>
        public static string RequireDefinitionCode(string? code)
        {
            var text = code?.Trim().ToUpperInvariant();
            if (string.IsNullOrEmpty(text) || !DefinitionCodePattern().IsMatch(text))
                throw WmsErrors.ItemDefinitionCodeInvalid;
            return text;
        }

        /// <summary>Addan kod üretir ("Açık Mavi" → ACIKMAVI); kullanılan kodlarla çakışırsa sonuna sayı eklenir.</summary>
        public static string UniqueCodeFromName(string name, IReadOnlyCollection<string> usedCodes, int maxLength = CodeMaxLength)
        {
            var baseCode = WmsImportText.CodeFromName(name, maxLength) ?? WmsImportText.ShortHash(name);
            var used = new HashSet<string>(usedCodes, StringComparer.OrdinalIgnoreCase);
            if (!used.Contains(baseCode))
                return baseCode;

            for (var suffix = 2; ; suffix++)
            {
                var tail = suffix.ToString();
                var candidate = baseCode[..Math.Min(baseCode.Length, maxLength - tail.Length)] + tail;
                if (!used.Contains(candidate))
                    return candidate;
            }
        }

        public static bool SameText(string? left, string? right) =>
            string.Equals(left?.Trim(), right?.Trim(), StringComparison.CurrentCultureIgnoreCase);

        /// <summary>
        /// İşi tek veritabanı işleminde çalıştırır. Bağlantı hatasında baştan denenir; her denemede izlenen kayıtlar atılır, iş kendi
        /// verisini yeniden okur.
        /// </summary>
        public static Task InTransactionAsync(WmsDbContext context, Func<CancellationToken, Task> work, CancellationToken cancellationToken)
        {
            var strategy = context.Database.CreateExecutionStrategy();
            return strategy.ExecuteAsync(async ct =>
            {
                context.ChangeTracker.Clear();
                await using var transaction = await context.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
                try
                {
                    await work(ct);
                    await context.SaveChangesAsync(ct);
                    await transaction.CommitAsync(ct);
                }
                catch
                {
                    context.ChangeTracker.Clear();
                    throw;
                }
            }, cancellationToken);
        }

        [GeneratedRegex("^[A-Z0-9_]{1,30}$")]
        private static partial Regex DefinitionCodePattern();
    }
}
