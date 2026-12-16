#nullable enable

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.DTOs.KnowledgeBase;
using Ai.Application.Repositories;
using Ai.Application.Services;
using Ai.Domain.Entities;
using Application.Repositories;
using Domain.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace Ai.Persistance.Concretes.Services
{
    /// <summary>
    /// AI hafızası (dbo.KnowledgeBaseEntries, MemoryScope dolu kayıtlar). Firma hafızası kullanıcının şirketindeki herkesindir;
    /// kişisel hafıza yalnız sahibinindir. Kayıt sistemin "Bilgi" tipiyle yazılır; Bilgi Bankası ekranı ve onun AI metni hafıza
    /// kayıtlarını okumaz (<see cref="KnowledgeBaseService"/>). AI'a her soruda doğrudan okunur, önbellek tutulmaz: sohbette
    /// yazılan kayıt bir sonraki soruda geçerlidir.
    /// </summary>
    public sealed class AiMemoryService(
        IKnowledgeBaseEntryRepository entryRepository,
        IKnowledgeBaseTypeRepository typeRepository,
        IUserRepository userRepository) : IAiMemoryService
    {
        private const int TitleMaxLength = 200;
        private const int ContentMaxLength = 1000;
        private const int ReasonMaxLength = 1000;

        /// <summary>Kapsam başına en çok kayıt; hepsi AI'a verilir, bu yüzden sınır yazarken de uygulanır.</summary>
        private static readonly IReadOnlyDictionary<string, int> MaxEntries = new Dictionary<string, int>(StringComparer.Ordinal)
        {
            [AiMemoryScopes.Company] = 100,
            [AiMemoryScopes.Personal] = 50,
        };

        private static readonly StringComparer TitleComparer = StringComparer.Create(CultureInfo.GetCultureInfo("tr-TR"), ignoreCase: true);

        /// <inheritdoc />
        public async Task<List<AiMemoryResponse>> GetListAsync(Guid userId, AiMemoryAppRequest request, CancellationToken cancellationToken = default)
        {
            var app = ValidateApp(request?.AppCode);
            var companyId = await GetCompanyIdAsync(userId, cancellationToken);

            var rows = await VisibleEntries(app, companyId, userId)
                .AsNoTracking()
                .OrderByDescending(e => e.UpdatedDate)
                .ToListAsync(cancellationToken);

            var names = await GetUserNamesAsync(rows.Select(r => r.CreatedByUserId), cancellationToken);
            return rows.Select(e => ToResponse(e, names)).ToList();
        }

        /// <inheritdoc />
        public async Task<AiMemoryResponse> UpdateAsync(Guid userId, Guid id, UpdateAiMemoryRequest request, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(request);
            var entity = await GetVisibleAsync(userId, id, cancellationToken);
            var (title, content, reason) = ValidateText(request.Title, request.Content, request.Reason);
            await EnsureUniqueTitleAsync(entity.AppCode, entity.CompanyId!.Value, entity.MemoryScope!, entity.OwnerUserId, title, entity.Id, cancellationToken);

            entity.Title = title;
            entity.Content = content;
            entity.Reason = reason;
            entity.IsActive = request.IsActive;
            entity.UpdatedDate = DateTime.UtcNow;
            await entryRepository.SaveChangesAsync();

            var names = await GetUserNamesAsync([entity.CreatedByUserId], cancellationToken);
            return ToResponse(entity, names);
        }

        /// <inheritdoc />
        public async Task DeleteAsync(Guid userId, Guid id, CancellationToken cancellationToken = default)
        {
            var entity = await GetVisibleAsync(userId, id, cancellationToken);
            entryRepository.Remove(entity);
            await entryRepository.SaveChangesAsync();
        }

        /// <inheritdoc />
        public async Task<AiMemorySaveResult> SaveAsync(SaveAiMemoryCommand command, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(command);
            var app = ValidateApp(command.AppCode);
            var scope = ValidateScope(command.Scope);
            var companyId = await GetCompanyIdAsync(command.UserId, cancellationToken);
            var (title, content, reason) = ValidateText(command.Title, command.Content, command.Reason);
            Guid? ownerId = scope == AiMemoryScopes.Personal ? command.UserId : null;

            var scopeEntries = await ScopeEntries(app, companyId, scope, ownerId).ToListAsync(cancellationToken);
            var now = DateTime.UtcNow;
            var names = await GetUserNamesAsync([command.UserId], cancellationToken);

            // Aynı konuda yeni kayıt açılmaz: model var olan kaydın başlığını yazarak günceller
            if (scopeEntries.FirstOrDefault(e => TitleComparer.Equals(e.Title, title)) is { } existing)
            {
                existing.Content = content;
                existing.Reason = reason;
                existing.IsActive = true;
                existing.ConversationId = command.ConversationId ?? existing.ConversationId;
                existing.UpdatedDate = now;
                await entryRepository.SaveChangesAsync();
                return new AiMemorySaveResult(ToResponse(existing, await GetUserNamesAsync([existing.CreatedByUserId], cancellationToken)), IsUpdate: true);
            }

            if (scopeEntries.Count >= MaxEntries[scope])
                throw AppErrors.KnowledgeBaseInvalidRequest(
                    $"Hafıza dolu ({MaxEntries[scope]} kayıt). Aynı konudaki bir kaydı güncelleyin ya da gereksiz bir kaydı silin.");

            var type = await typeRepository
                .GetWhere(t => t.IsSystem && t.Usage == KnowledgeBaseUsages.Knowledge)
                .OrderBy(t => t.SortOrder)
                .FirstOrDefaultAsync(cancellationToken)
                ?? throw AppErrors.KnowledgeBaseInvalidRequest("Bilgi bankası tipleri tanımlı değil (migration çalıştırılmamış).");

            var entity = new KnowledgeBaseEntry
            {
                Id = Guid.NewGuid(),
                AppCode = app,
                CompanyId = companyId,
                TypeId = type.Id,
                Title = title,
                Content = content,
                Reason = reason,
                MemoryScope = scope,
                OwnerUserId = ownerId,
                CreatedByUserId = command.UserId,
                ConversationId = command.ConversationId,
                IsActive = true,
                CreatedDate = now,
                UpdatedDate = now
            };
            await entryRepository.AddAsync(entity);
            await entryRepository.SaveChangesAsync();
            return new AiMemorySaveResult(ToResponse(entity, names), IsUpdate: false);
        }

        /// <inheritdoc />
        public async Task<AiMemoryResponse?> ForgetAsync(ForgetAiMemoryCommand command, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(command);
            var app = ValidateApp(command.AppCode);
            var scope = ValidateScope(command.Scope);
            var companyId = await GetCompanyIdAsync(command.UserId, cancellationToken);
            var title = command.Title?.Trim();
            if (string.IsNullOrEmpty(title))
                throw AppErrors.KnowledgeBaseInvalidRequest("Silinecek kaydın başlığı zorunludur.");

            var entries = await ScopeEntries(app, companyId, scope, scope == AiMemoryScopes.Personal ? command.UserId : null)
                .ToListAsync(cancellationToken);
            if (entries.FirstOrDefault(e => TitleComparer.Equals(e.Title, title)) is not { } entity)
                return null;

            var names = await GetUserNamesAsync([entity.CreatedByUserId], cancellationToken);
            var response = ToResponse(entity, names);
            entryRepository.Remove(entity);
            await entryRepository.SaveChangesAsync();
            return response;
        }

        /// <inheritdoc />
        public async Task<IReadOnlyList<AiMemoryPromptEntry>> GetPromptEntriesAsync(Guid companyId, Guid? userId, string appCode, CancellationToken cancellationToken = default)
        {
            if (!AiMemoryApps.All.Contains(appCode))
                return [];

            var rows = await entryRepository
                .GetWhere(e => e.AppCode == appCode && e.CompanyId == companyId && e.IsActive
                    && (e.MemoryScope == AiMemoryScopes.Company
                        || (userId != null && e.MemoryScope == AiMemoryScopes.Personal && e.OwnerUserId == userId)), tracking: false)
                .OrderByDescending(e => e.UpdatedDate)
                .Select(e => new AiMemoryPromptEntry(e.MemoryScope!, e.Title, e.Content, e.Reason, e.UpdatedDate))
                .ToListAsync(cancellationToken);

            // Sınırdan fazlası ancak eski kayıtlarda olur (sınır yazarken uygulanır); en yeniler kalır
            return rows
                .GroupBy(e => e.Scope)
                .SelectMany(group => group.Take(MaxEntries.GetValueOrDefault(group.Key)))
                .ToList();
        }

        // ══════════════════════════════════════════════════════════════════════════════
        // YARDIMCILAR
        // ══════════════════════════════════════════════════════════════════════════════

        /// <summary>Kullanıcının görebildiği hafıza: şirketinin firma hafızası ve kendi kişisel hafızası.</summary>
        private IQueryable<KnowledgeBaseEntry> VisibleEntries(string app, Guid companyId, Guid userId) =>
            entryRepository.GetWhere(e => e.AppCode == app && e.CompanyId == companyId
                && (e.MemoryScope == AiMemoryScopes.Company || (e.MemoryScope == AiMemoryScopes.Personal && e.OwnerUserId == userId)));

        private IQueryable<KnowledgeBaseEntry> ScopeEntries(string app, Guid companyId, string scope, Guid? ownerId) =>
            entryRepository.GetWhere(e => e.AppCode == app && e.CompanyId == companyId && e.MemoryScope == scope && e.OwnerUserId == ownerId);

        private async Task<KnowledgeBaseEntry> GetVisibleAsync(Guid userId, Guid id, CancellationToken cancellationToken)
        {
            var companyId = await GetCompanyIdAsync(userId, cancellationToken);
            return await entryRepository
                .GetWhere(e => e.Id == id && e.CompanyId == companyId
                    && (e.MemoryScope == AiMemoryScopes.Company || (e.MemoryScope == AiMemoryScopes.Personal && e.OwnerUserId == userId)))
                .FirstOrDefaultAsync(cancellationToken)
                ?? throw AppErrors.AiMemoryNotFound;
        }

        /// <summary>Kapsamda başlık tekildir: AI aynı konuyu başlığıyla bulup günceller.</summary>
        private async Task EnsureUniqueTitleAsync(string app, Guid companyId, string scope, Guid? ownerId, string title, Guid exceptId, CancellationToken cancellationToken)
        {
            var titles = await ScopeEntries(app, companyId, scope, ownerId)
                .Where(e => e.Id != exceptId)
                .Select(e => e.Title)
                .ToListAsync(cancellationToken);
            if (titles.Exists(t => TitleComparer.Equals(t, title)))
                throw AppErrors.KnowledgeBaseInvalidRequest("Hafızada bu başlıkta başka bir kayıt var; başka bir başlık yazın.");
        }

        private static string ValidateApp(string? appCode)
        {
            var code = appCode?.Trim().ToUpperInvariant();
            if (string.IsNullOrEmpty(code) || !AiMemoryApps.All.Contains(code))
                throw AppErrors.KnowledgeBaseInvalidRequest("Geçerli bir uygulama seçin.");
            return code;
        }

        private static string ValidateScope(string? scope)
        {
            var code = scope?.Trim().ToLowerInvariant();
            if (string.IsNullOrEmpty(code) || !AiMemoryScopes.All.Contains(code))
                throw AppErrors.KnowledgeBaseInvalidRequest("Kapsam company ya da personal olmalıdır.");
            return code;
        }

        private static (string Title, string Content, string? Reason) ValidateText(string? title, string? content, string? reason)
        {
            var t = title?.Trim();
            var c = content?.Trim();
            var r = reason?.Trim();
            if (string.IsNullOrEmpty(t) || t.Length > TitleMaxLength)
                throw AppErrors.KnowledgeBaseInvalidRequest($"Başlık zorunludur ve en fazla {TitleMaxLength} karakter olabilir.");
            if (string.IsNullOrEmpty(c) || c.Length > ContentMaxLength)
                throw AppErrors.KnowledgeBaseInvalidRequest($"Metin zorunludur ve en fazla {ContentMaxLength} karakter olabilir.");
            if (r?.Length > ReasonMaxLength)
                throw AppErrors.KnowledgeBaseInvalidRequest($"Neden en fazla {ReasonMaxLength} karakter olabilir.");
            return (t, c, string.IsNullOrEmpty(r) ? null : r);
        }

        private async Task<Guid> GetCompanyIdAsync(Guid userId, CancellationToken cancellationToken)
        {
            var companyId = await userRepository
                .GetWhere(u => u.Id == userId, tracking: false)
                .Select(u => u.CompanyId)
                .FirstOrDefaultAsync(cancellationToken);

            return companyId ?? throw AppErrors.KnowledgeBaseAccessDenied;
        }

        private async Task<IReadOnlyDictionary<Guid, string>> GetUserNamesAsync(IEnumerable<Guid?> userIds, CancellationToken cancellationToken)
        {
            var ids = userIds.OfType<Guid>().Distinct().ToList();
            if (ids.Count == 0)
                return new Dictionary<Guid, string>();

            var users = await userRepository
                .GetWhere(u => ids.Contains(u.Id), tracking: false)
                .Select(u => new { u.Id, u.Name, u.LastName })
                .ToListAsync(cancellationToken);
            return users
                .Select(u => (u.Id, Name: $"{u.Name} {u.LastName}".Trim()))
                .Where(u => u.Name.Length > 0)
                .ToDictionary(u => u.Id, u => u.Name);
        }

        private static AiMemoryResponse ToResponse(KnowledgeBaseEntry e, IReadOnlyDictionary<Guid, string> names) =>
            new(e.Id, e.AppCode, e.MemoryScope!, e.Title, e.Content, e.Reason, e.IsActive,
                e.CreatedByUserId is { } createdBy ? names.GetValueOrDefault(createdBy) : null,
                e.ConversationId, e.CreatedDate, e.UpdatedDate);
    }
}
