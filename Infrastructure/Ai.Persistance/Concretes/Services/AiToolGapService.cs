using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.DTOs.AiToolGap;
using Application.DTOs.Common;
using Ai.Application.Repositories;
using Extension.Application.Repositories;
using Ai.Application.Services;
using Ai.Domain.Entities;
using Domain.Exceptions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Ai.Persistance.Concretes.Services
{
    /// <summary>
    /// Tool yetersizlik kayıtları (AiToolGaps) ve tür kataloğu (AiToolGapReasons).
    /// Tür kataloğu değişiklikleri kayıt açmaya IAiChatContextService önbelleği (ConfigCacheSeconds) dolunca yansır.
    /// </summary>
    public class AiToolGapService : IAiToolGapService
    {
        private const int MaxPageSize = 200;
        private const int RequestTextMaxLength = 4000;
        private const int ToolNameMaxLength = 100;
        private const int ErrorMessageMaxLength = 2000;
        private const int ResolutionNoteMaxLength = 2000;

        private readonly IAiToolGapRepository _gapRepository;
        private readonly IAiToolGapReasonRepository _reasonRepository;
        private readonly IExtensionDefinitionRepository _extensionRepository;
        private readonly IAiChatContextService _contextService;
        private readonly ILogger<AiToolGapService> _logger;

        public AiToolGapService(
            IAiToolGapRepository gapRepository,
            IAiToolGapReasonRepository reasonRepository,
            IExtensionDefinitionRepository extensionRepository,
            IAiChatContextService contextService,
            ILogger<AiToolGapService> logger)
        {
            _gapRepository = gapRepository;
            _reasonRepository = reasonRepository;
            _extensionRepository = extensionRepository;
            _contextService = contextService;
            _logger = logger;
        }

        // ══════════════════════════════════════════════════════════════════════════════
        // RECORD (AI chat akışı)
        // ══════════════════════════════════════════════════════════════════════════════

        /// <inheritdoc />
        public async Task RecordAsync(RecordAiToolGapRequest request, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(request);

            AiToolGap? gap = null;
            try
            {
                var reasonCode = request.ReasonCode.ToString();
                var reason = (await _contextService.GetToolGapReasonsAsync(cancellationToken))
                    .FirstOrDefault(r => string.Equals(r.Code, reasonCode, StringComparison.OrdinalIgnoreCase));

                if (reason is not { IsActive: true })
                    return;

                var toolName = Truncate(request.ToolName, ToolNameMaxLength);

                // Kuyruk aynı mesajı tekrar işlerse ikinci kayıt açılmaz.
                var exists = await _gapRepository
                    .GetWhere(g => g.UserMessageId == request.UserMessageId && g.AiToolGapReasonId == reason.Id && g.ToolName == toolName, tracking: false)
                    .AnyAsync(cancellationToken);

                if (exists)
                    return;

                gap = new AiToolGap
                {
                    Id = Guid.NewGuid(),
                    AiToolGapReasonId = reason.Id,
                    CompanyId = request.CompanyId,
                    ExtensionId = request.ExtensionId,
                    ConversationId = request.ConversationId,
                    UserMessageId = request.UserMessageId,
                    UserId = request.UserId,
                    AssistantId = request.AssistantId,
                    RequestText = Truncate(request.RequestText?.Trim(), RequestTextMaxLength) ?? string.Empty,
                    ToolName = toolName,
                    ToolArgumentsJson = request.ToolArgumentsJson,
                    ErrorMessage = Truncate(request.ErrorMessage, ErrorMessageMaxLength),
                    ContextJson = request.ContextJson,
                    IsResolved = false,
                    CreatedDate = DateTime.UtcNow,
                    UpdatedDate = DateTime.UtcNow
                };

                await _gapRepository.AddAsync(gap);
                await _gapRepository.SaveChangesAsync();
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // Kayıt tutulamaması sohbeti bozmamalı. Eklenemeyen kayıt context'ten ayrılır ki
                // aynı scope'taki sonraki SaveChanges onu tekrar yazmaya çalışmasın.
                if (gap is not null)
                    _gapRepository.Remove(gap);

                _logger.LogWarning(ex, "Tool yetersizlik kaydı yazılamadı. Reason={Reason}, ConversationId={ConversationId}", request.ReasonCode, request.ConversationId);
            }
        }

        // ══════════════════════════════════════════════════════════════════════════════
        // GAPS (admin)
        // ══════════════════════════════════════════════════════════════════════════════

        /// <inheritdoc />
        public async Task<PagedResult<AiToolGapResponse>> GetPagedAsync(AiToolGapPagedRequest request)
        {
            var pageNumber = Math.Max(1, request.PageNumber);
            var pageSize = Math.Clamp(request.PageSize, 1, MaxPageSize);

            var query = _gapRepository.GetAll(tracking: false);

            if (request.CompanyId is { } companyId)
                query = query.Where(g => g.CompanyId == companyId);

            if (request.AiToolGapReasonId is { } reasonId)
                query = query.Where(g => g.AiToolGapReasonId == reasonId);

            if (request.ExtensionId is { } extensionId)
                query = query.Where(g => g.ExtensionId == extensionId);

            if (request.IsResolved is { } isResolved)
                query = query.Where(g => g.IsResolved == isResolved);

            if (!string.IsNullOrWhiteSpace(request.SearchTerm))
            {
                var term = request.SearchTerm.Trim();
                query = query.Where(g => g.RequestText.Contains(term) || (g.ToolName != null && g.ToolName.Contains(term)));
            }

            var totalCount = await query.CountAsync();

            var gaps = await query
                .Include(g => g.AiToolGapReason)
                .OrderByDescending(g => g.CreatedDate)
                .Skip((pageNumber - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            var extensionCodes = await ResolveExtensionCodesAsync(gaps);

            return PagedResult<AiToolGapResponse>.Create(gaps.Select(g => MapToResponse(g, extensionCodes)).ToList(), pageNumber, pageSize, totalCount);
        }

        /// <inheritdoc />
        public async Task<AiToolGapResponse> GetByIdAsync(Guid id)
        {
            var gap = await _gapRepository
                .GetWhere(g => g.Id == id, tracking: false)
                .Include(g => g.AiToolGapReason)
                .FirstOrDefaultAsync()
                ?? throw AppErrors.AiToolGapNotFound;

            return MapToResponse(gap, await ResolveExtensionCodesAsync([gap]));
        }

        /// <inheritdoc />
        public async Task UpdateAsync(Guid id, UpdateAiToolGapRequest request)
        {
            var gap = await _gapRepository.GetByIdAsync(id)
                ?? throw AppErrors.AiToolGapNotFound;

            // Çözüm tarihi yalnızca açık → çözüldü geçişinde atanır; tekrar açılırsa temizlenir.
            if (request.IsResolved && !gap.IsResolved)
                gap.ResolvedDate = DateTime.UtcNow;
            else if (!request.IsResolved)
                gap.ResolvedDate = null;

            gap.IsResolved = request.IsResolved;
            gap.ResolutionNote = Truncate(request.ResolutionNote?.Trim(), ResolutionNoteMaxLength);
            gap.UpdatedDate = DateTime.UtcNow;

            _gapRepository.Update(gap);
            await _gapRepository.SaveChangesAsync();
        }

        /// <inheritdoc />
        public async Task DeleteAsync(Guid id)
        {
            var gap = await _gapRepository.GetByIdAsync(id)
                ?? throw AppErrors.AiToolGapNotFound;

            _gapRepository.Remove(gap);
            await _gapRepository.SaveChangesAsync();
        }

        // ══════════════════════════════════════════════════════════════════════════════
        // REASONS (admin)
        // ══════════════════════════════════════════════════════════════════════════════

        /// <inheritdoc />
        public async Task<List<AiToolGapReasonResponse>> GetReasonsAsync()
        {
            var reasons = await _reasonRepository
                .GetAll(tracking: false)
                .OrderBy(r => r.SortOrder)
                .ThenBy(r => r.Name)
                .ToListAsync();

            return reasons.Select(MapToReasonResponse).ToList();
        }

        /// <inheritdoc />
        public async Task UpdateReasonAsync(Guid id, UpdateAiToolGapReasonRequest request)
        {
            var reason = await _reasonRepository.GetByIdAsync(id)
                ?? throw AppErrors.AiToolGapReasonNotFound;

            reason.Name = request.Name;
            reason.Description = request.Description;
            reason.IsActive = request.IsActive;
            reason.SortOrder = request.SortOrder;
            reason.UpdatedDate = DateTime.UtcNow;

            _reasonRepository.Update(reason);
            await _reasonRepository.SaveChangesAsync();
        }

        // ══════════════════════════════════════════════════════════════════════════════
        // HELPERS
        // ══════════════════════════════════════════════════════════════════════════════

        private static string? Truncate(string? value, int maxLength)
            => value is { Length: > 0 } && value.Length > maxLength ? value[..maxLength] : value;

        /// <summary>
        /// Extension kodlari Extension.Domain katmaninda yasadigi icin AiToolGap uzerinde navigation yoktur;
        /// kodlar ExtensionId uzerinden tek sorguda cozulur.
        /// </summary>
        private async Task<Dictionary<Guid, string>> ResolveExtensionCodesAsync(IReadOnlyCollection<AiToolGap> gaps)
        {
            var extensionIds = gaps.Where(g => g.ExtensionId.HasValue).Select(g => g.ExtensionId!.Value).Distinct().ToList();
            if (extensionIds.Count == 0)
                return [];

            return await _extensionRepository
                .GetWhere(e => extensionIds.Contains(e.Id), tracking: false)
                .ToDictionaryAsync(e => e.Id, e => e.Code);
        }

        private static AiToolGapResponse MapToResponse(AiToolGap gap, IReadOnlyDictionary<Guid, string> extensionCodes)
        {
            return new AiToolGapResponse(
                gap.Id,
                gap.AiToolGapReasonId,
                gap.AiToolGapReason.Code,
                gap.AiToolGapReason.Name,
                gap.CompanyId,
                gap.ExtensionId,
                gap.ExtensionId is { } extensionId && extensionCodes.TryGetValue(extensionId, out var extensionCode) ? extensionCode : null,
                gap.ConversationId,
                gap.UserMessageId,
                gap.UserId,
                gap.AssistantId,
                gap.RequestText,
                gap.ToolName,
                gap.ToolArgumentsJson,
                gap.ErrorMessage,
                gap.ContextJson,
                gap.IsResolved,
                gap.ResolvedDate,
                gap.ResolutionNote,
                gap.CreatedDate,
                gap.UpdatedDate);
        }

        private static AiToolGapReasonResponse MapToReasonResponse(AiToolGapReason reason)
        {
            return new AiToolGapReasonResponse(
                reason.Id,
                reason.Code,
                reason.Name,
                reason.Description,
                reason.IsActive,
                reason.SortOrder,
                reason.CreatedDate,
                reason.UpdatedDate);
        }
    }
}
