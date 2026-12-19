using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.DTOs.KnowledgeBase;
using Ai.Application.Repositories;
using Ai.Application.Services;
using Ai.Domain.Entities;
using Application.Services;
using Domain.Exceptions;
using Extension.Application.DTOs.MarketplaceQuestions;
using Microsoft.EntityFrameworkCore;

namespace Ai.Persistance.Concretes.Services
{
    /// <inheritdoc cref="IKnowledgeBaseCopyService"/>
    /// <remarks>
    /// Kopya kaynağın başlığını, metnini ve durumunu taşır; uygulamanın sonuna eklenir. Tip bütün uygulamalarda geçiyorsa
    /// aynı tip, yalnız kaynağın uygulamasınınsa sistem "Bilgi" tipi kullanılır. Soru &amp; Cevap'ta konu "Genel" olur.
    /// </remarks>
    public sealed class KnowledgeBaseCopyService(
        IKnowledgeBaseEntryRepository entryRepository,
        IKnowledgeBaseTypeRepository typeRepository,
        IRoleMenuService roleMenuService) : IKnowledgeBaseCopyService
    {
        private const int SortOrderStep = 10;
        private const int MaxSortOrder = 99999;

        /// <inheritdoc />
        public async Task<IReadOnlyList<string>> AddCopiesAsync(
            Guid userId,
            KnowledgeBaseEntry source,
            KnowledgeBaseType sourceType,
            IReadOnlyCollection<string>? appCodes,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(source);
            ArgumentNullException.ThrowIfNull(sourceType);
            var targets = (appCodes ?? [])
                .Select(c => c?.Trim().ToUpperInvariant() ?? string.Empty)
                .Where(c => c.Length > 0 && c != source.AppCode)
                .Distinct(StringComparer.Ordinal)
                .ToList();
            if (targets.Count == 0)
                return [];

            if (sourceType.Usage != KnowledgeBaseUsages.Knowledge || source.CompanyId is not { } companyId)
                throw AppErrors.KnowledgeBaseInvalidRequest("Başka uygulamalara yalnız firmanıza özel bilgi eklenebilir.");
            if (source.ExtensionId is not null || !string.IsNullOrEmpty(source.ProductCode))
                throw AppErrors.KnowledgeBaseInvalidRequest("Bir eklentiye ya da ürüne bağlı bilgi başka uygulamalara eklenemez.");

            foreach (var app in targets)
            {
                if (!KnowledgeBaseApps.Info.TryGetValue(app, out var info))
                    throw AppErrors.KnowledgeBaseInvalidRequest("Bilginin ekleneceği uygulamalardan biri geçersiz.");
                if (!await roleMenuService.IsUserAuthorizedMenuAsync(userId, info.KnowledgeMenuUrl))
                    throw AppErrors.MenuAccessDenied;
                if (source.Content.Length > info.ContentMaxLength)
                    throw AppErrors.KnowledgeBaseInvalidRequest(
                        $"{info.Name} Bilgi Bankası'nda metin en fazla {info.ContentMaxLength} karakter olabilir; bu uygulamayı seçimden çıkarın.");
            }

            var typeId = sourceType.AppCode is null && sourceType.IsActive
                ? sourceType.Id
                : await GetSystemKnowledgeTypeIdAsync(cancellationToken);
            var copies = new List<KnowledgeBaseEntry>(targets.Count);
            foreach (var app in targets)
            {
                copies.Add(new KnowledgeBaseEntry
                {
                    Id = Guid.NewGuid(),
                    AppCode = app,
                    CompanyId = companyId,
                    TypeId = typeId,
                    Title = source.Title,
                    Content = source.Content,
                    Category = app == KnowledgeBaseApps.MarketplaceQuestions ? MarketplaceQuestionKnowledgeCategories.General : null,
                    SortOrder = await NextSortOrderAsync(app, companyId, cancellationToken),
                    IsActive = source.IsActive,
                    CreatedDate = source.CreatedDate,
                    UpdatedDate = source.UpdatedDate
                });
            }

            await entryRepository.AddRangeAsync(copies);
            return targets;
        }

        private async Task<int> NextSortOrderAsync(string app, Guid companyId, CancellationToken cancellationToken)
        {
            var max = await entryRepository
                .GetWhere(e => e.AppCode == app && e.CompanyId == companyId && e.KnowledgeType.Usage == KnowledgeBaseUsages.Knowledge, tracking: false)
                .MaxAsync(e => (int?)e.SortOrder, cancellationToken);
            return Math.Min((max ?? 0) + SortOrderStep, MaxSortOrder);
        }

        private async Task<Guid> GetSystemKnowledgeTypeIdAsync(CancellationToken cancellationToken) =>
            await typeRepository
                .GetWhere(t => t.IsSystem && t.Usage == KnowledgeBaseUsages.Knowledge && t.AppCode == null, tracking: false)
                .OrderBy(t => t.SortOrder)
                .Select(t => (Guid?)t.Id)
                .FirstOrDefaultAsync(cancellationToken)
            ?? throw AppErrors.KnowledgeBaseInvalidRequest("Bilgi bankası tipleri tanımlı değil.");
    }
}
