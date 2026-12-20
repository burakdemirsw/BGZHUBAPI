using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Wms.Application.DTOs.Common;
using Wms.Application.DTOs.Item;
using Wms.Application.Services;
using Wms.Domain.Entities;
using Wms.Domain.Entities.Common;
using Wms.Domain.Enums;
using Wms.Domain.Exceptions;
using Wms.Persistance.Concretes.Services.Items;
using Wms.Persistance.Context;

namespace Wms.Persistance.Concretes.Services.Descriptions
{
    /// <inheritdoc cref="IWmsDescriptionService" />
    public sealed class WmsDescriptionService(WmsDbContext context) : IWmsDescriptionService
    {
        private const string Lang = WmsDefaults.LangCode;

        /// <inheritdoc />
        public async Task<List<WmsLanguageOption>> GetLanguagesAsync(CancellationToken cancellationToken = default) =>
            (await LoadLanguagesAsync(cancellationToken)).Where(l => l.IsActive).Select(l => l.Option).ToList();

        /// <inheritdoc />
        public async Task<IReadOnlyDictionary<TKey, IReadOnlyList<WmsDescriptionItem>>> GetAsync<TDesc, TKey>(
            Guid? companyId, IEnumerable<TKey> codes, CancellationToken cancellationToken = default)
            where TDesc : WmsBaseEntity, new()
            where TKey : notnull
        {
            var table = DescTable<TDesc>.For<TKey>();
            var keys = codes.Distinct(DescTable<TDesc>.Comparer<TKey>()).ToList();
            if (keys.Count == 0)
                return new Dictionary<TKey, IReadOnlyList<WmsDescriptionItem>>(DescTable<TDesc>.Comparer<TKey>());

            var rows = await context.Set<TDesc>().AsNoTracking().Where(table.Filter(companyId, keys)).ToListAsync(cancellationToken);
            return rows
                .GroupBy(r => (TKey)table.Code.GetValue(r)!, DescTable<TDesc>.Comparer<TKey>())
                .ToDictionary(
                    g => g.Key,
                    g => (IReadOnlyList<WmsDescriptionItem>)g
                        .Select(r => new WmsDescriptionItem((string)table.Lang.GetValue(r)!, (string)table.Text.GetValue(r)!))
                        .OrderBy(i => string.Equals(i.LangCode, Lang, StringComparison.OrdinalIgnoreCase) ? 0 : 1)
                        .ThenBy(i => i.LangCode, StringComparer.OrdinalIgnoreCase)
                        .ToList(),
                    DescTable<TDesc>.Comparer<TKey>());
        }

        /// <inheritdoc />
        public IQueryable<TDesc> Query<TDesc>() where TDesc : WmsBaseEntity => context.Set<TDesc>().AsNoTracking();

        /// <inheritdoc />
        public async Task StageAsync<TDesc, TKey>(Guid? companyId, TKey code, IReadOnlyCollection<WmsDescriptionItem>? items, Guid userId,
            CancellationToken cancellationToken = default)
            where TDesc : WmsBaseEntity, new()
            where TKey : notnull
        {
            if (items is null)
                return;

            var table = DescTable<TDesc>.For<TKey>();
            var set = context.Set<TDesc>();
            var existing = await set.Where(table.Filter(companyId, [code])).ToListAsync(cancellationToken);
            var existingLangs = existing.Select(r => (string)table.Lang.GetValue(r)!).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var wanted = await ValidateAsync(items, existingLangs, MaxLength<TDesc>(table.Text.Name), cancellationToken);

            var now = DateTime.UtcNow;
            foreach (var row in existing)
            {
                var lang = (string)table.Lang.GetValue(row)!;
                if (!wanted.TryGetValue(lang, out var text))
                {
                    set.Remove(row);
                }
                else if (!string.Equals((string)table.Text.GetValue(row)!, text, StringComparison.Ordinal))
                {
                    table.Text.SetValue(row, text);
                    row.LastUpdatedUserId = userId;
                    row.UpdatedDate = now;
                }
            }

            foreach (var (lang, text) in wanted.Where(w => !existingLangs.Contains(w.Key)))
            {
                var row = new TDesc
                {
                    Id = Guid.NewGuid(),
                    CreatedUserId = userId,
                    LastUpdatedUserId = userId,
                    CreatedDate = now,
                    UpdatedDate = now
                };
                table.Company?.SetValue(row, companyId ?? throw new InvalidOperationException($"{typeof(TDesc).Name}: şirket gerekli."));
                table.Code.SetValue(row, code);
                table.Lang.SetValue(row, lang);
                table.Text.SetValue(row, text);
                set.Add(row);
            }
        }

        /// <inheritdoc />
        public Task InTransactionAsync(Func<CancellationToken, Task> work, CancellationToken cancellationToken = default) =>
            WmsItemWrite.InTransactionAsync(context, work, cancellationToken);

        /// <summary>
        /// Gelen adları temizler ve denetler: dil tanımlı ve açık olmalı (kayıtta zaten duran kapalı dil korunur), aynı dil iki kez
        /// yazılmaz, zorunlu dil dolu olmalı, ad tablonun sınırını aşmaz. Boş ad o dili silmek demektir. Dönen sözlük dil → ad.
        /// </summary>
        private async Task<Dictionary<string, string>> ValidateAsync(IReadOnlyCollection<WmsDescriptionItem> items,
            IReadOnlySet<string> existingLangs, int? maxLength, CancellationToken ct)
        {
            var languages = (await LoadLanguagesAsync(ct)).ToDictionary(l => l.Option.Code, StringComparer.OrdinalIgnoreCase);
            string NameOf(string code) => languages.TryGetValue(code, out var l) ? l.Option.Description : code;

            var wanted = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var item in items)
            {
                var code = item.LangCode?.Trim().ToUpperInvariant();
                if (string.IsNullOrEmpty(code) || !languages.TryGetValue(code, out var language)
                    || (!language.IsActive && !existingLangs.Contains(code)))
                    throw WmsErrors.DescriptionLanguageInvalid(item.LangCode ?? string.Empty);
                if (!seen.Add(code))
                    throw WmsErrors.DescriptionLanguageRepeated(NameOf(code));

                var text = item.Description?.Trim();
                if (string.IsNullOrEmpty(text))
                    continue;
                if (maxLength is { } max && text.Length > max)
                    throw WmsErrors.DescriptionTooLong(NameOf(code), max);
                wanted[language.Option.Code] = text;
            }

            var missing = languages.Values.FirstOrDefault(l => l.Option.IsRequired && !wanted.ContainsKey(l.Option.Code));
            if (missing is not null)
                throw WmsErrors.DescriptionRequired(missing.Option.Description);
            return wanted;
        }

        private async Task<List<LanguageRow>> LoadLanguagesAsync(CancellationToken ct)
        {
            var names = await context.Set<WmsDataLanguageDesc>().AsNoTracking()
                .Where(d => d.LangCode == Lang)
                .ToDictionaryAsync(d => d.DataLanguageCode, d => d.DataLanguageDescription, StringComparer.OrdinalIgnoreCase, ct);
            return (await context.Set<WmsDataLanguage>().AsNoTracking().ToListAsync(ct))
                .OrderByDescending(l => l.IsRequired)
                .ThenBy(l => l.DataLanguageCode)
                .Select(l => new LanguageRow(
                    new WmsLanguageOption(l.DataLanguageCode, names.GetValueOrDefault(l.DataLanguageCode) ?? l.DataLanguageCode, l.IsRequired),
                    l.IsActive))
                .ToList();
        }

        private int? MaxLength<TDesc>(string property) =>
            context.Model.FindEntityType(typeof(TDesc))?.FindProperty(property)?.GetMaxLength();

        private sealed record LanguageRow(WmsLanguageOption Option, bool IsActive);

        /// <summary>
        /// Desc tablosunun alanları, adla bulunur: LangCode dışındaki tek <c>...Code</c> alanı kod, tek <c>...Description</c> alanı ad,
        /// varsa <c>CompanyId</c>. Sorgu süzgeci ifade ağacıyla kurulur; değerler sorguya parametre olarak gider.
        /// </summary>
        private sealed class DescTable<TDesc> where TDesc : class
        {
            private static readonly DescTable<TDesc> Instance = new();

            public PropertyInfo Code { get; }
            public PropertyInfo Lang { get; }
            public PropertyInfo Text { get; }
            public PropertyInfo? Company { get; }

            private DescTable()
            {
                var props = typeof(TDesc).GetProperties(BindingFlags.Public | BindingFlags.Instance);
                Lang = props.Single(p => p.Name == nameof(WmsColorDesc.LangCode));
                Code = props.Single(p => p.Name.EndsWith("Code", StringComparison.Ordinal) && p.Name != Lang.Name
                                         && (p.PropertyType == typeof(string) || p.PropertyType == typeof(byte)));
                Text = props.Single(p => p.Name.EndsWith("Description", StringComparison.Ordinal) && p.PropertyType == typeof(string));
                Company = props.SingleOrDefault(p => p.Name == nameof(WmsColorDesc.CompanyId) && p.PropertyType == typeof(Guid));
            }

            public static DescTable<TDesc> For<TKey>() =>
                Instance.Code.PropertyType == typeof(TKey)
                    ? Instance
                    : throw new InvalidOperationException($"{typeof(TDesc).Name}: kod alanı {Instance.Code.PropertyType.Name}, {typeof(TKey).Name} verildi.");

            /// <summary>Kod karşılaştırması SQL Server'daki gibi büyük / küçük harf duyarsızdır.</summary>
            public static IEqualityComparer<TKey> Comparer<TKey>() =>
                typeof(TKey) == typeof(string) ? (IEqualityComparer<TKey>)StringComparer.OrdinalIgnoreCase : EqualityComparer<TKey>.Default;

            public Expression<Func<TDesc, bool>> Filter<TKey>(Guid? companyId, IReadOnlyCollection<TKey> keys)
            {
                var row = Expression.Parameter(typeof(TDesc), "d");
                Expression body = Expression.Call(typeof(Enumerable), nameof(Enumerable.Contains), [typeof(TKey)],
                    Expression.Property(Expression.Constant(new Holder<IReadOnlyCollection<TKey>>(keys)), nameof(Holder<int>.Value)),
                    Expression.Property(row, Code));
                if (Company is not null)
                {
                    var company = Expression.Property(Expression.Constant(new Holder<Guid>(companyId ?? Guid.Empty)), nameof(Holder<int>.Value));
                    body = Expression.AndAlso(Expression.Equal(Expression.Property(row, Company), company), body);
                }
                return Expression.Lambda<Func<TDesc, bool>>(body, row);
            }
        }

        /// <summary>Değeri sorguya sabit değil parametre olarak verir (EF kapanış değişkeni gibi görür).</summary>
        private sealed class Holder<T>(T value)
        {
            public T Value { get; } = value;
        }
    }
}
