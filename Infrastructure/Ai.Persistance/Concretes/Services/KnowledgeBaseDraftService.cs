using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.DTOs.KnowledgeBase;
using Ai.Application.Services;
using Application.Repositories;
using Application.Services;
using Domain.Exceptions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Ai.Persistance.Concretes.Services;

/// <inheritdoc />
public sealed class KnowledgeBaseDraftService(
    IKnowledgeBaseService knowledgeBaseService,
    IUserRepository userRepository,
    IAiAppModelService appModelService,
    IOpenAiClientService openAiClient,
    IAiCreditService aiCreditService,
    ILogger<KnowledgeBaseDraftService> logger) : IKnowledgeBaseDraftService
{
    /// <inheritdoc />
    public async Task<DraftKnowledgeBaseEntryResponse> DraftAsync(Guid userId, DraftKnowledgeBaseEntryRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var title = request.Title?.Trim();
        if (string.IsNullOrEmpty(title) || title.Length > KnowledgeBaseDraftPrompt.MaxTitleLength)
            throw AppErrors.KnowledgeBaseInvalidRequest($"Önce başlığı yazın (en fazla {KnowledgeBaseDraftPrompt.MaxTitleLength} karakter).");

        // Meta uygulamayı ve kullanıcının şirketini doğrular; talimat ve politika tiplerini yalnız Sistem Yöneticisi'ne verir.
        // Böylece kullanıcı yalnız ekleyebildiği türde metin yazdırır.
        var app = new KnowledgeBaseAppRequest(request.AppCode?.Trim().ToUpperInvariant() ?? "");
        var meta = await knowledgeBaseService.GetMetaAsync(userId, app, cancellationToken);
        var type = request.TypeId is { } typeId
            ? meta.Types.FirstOrDefault(t => t.Id == typeId) ?? throw AppErrors.KnowledgeBaseInvalidRequest("Geçerli (aktif) bir tip seçin.")
            : null;
        var usage = type?.Usage ?? KnowledgeBaseUsages.Knowledge;

        var companyId = await userRepository
            .GetWhere(u => u.Id == userId, tracking: false)
            .Select(u => u.CompanyId)
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw AppErrors.KnowledgeBaseAccessDenied;
        await aiCreditService.EnsureCreditAsync(companyId, app.AppCode, cancellationToken);
        var model = await appModelService.ResolveAsync(app.AppCode, companyId, cancellationToken)
            ?? throw AppErrors.KnowledgeBaseDraftModelMissing;

        // Pasif kayıtlar örnek verilmez: kullanıcının kapattığı bilgi yeni metne girmesin.
        var existing = (await knowledgeBaseService.GetEntriesAsync(userId, app, cancellationToken))
            .Where(e => e.IsActive && e.Id != request.EntryId)
            .ToList();

        var result = await openAiClient.SendChatCompletionAsync(
            KnowledgeBaseDraftPrompt.Instructions,
            [new OpenAiInputItem
            {
                Role = "user",
                Content = KnowledgeBaseDraftPrompt.BuildMessage(app.AppCode, usage, type, title, request.Content, request.Topic, existing)
            }],
            tools: null,
            logContext: new AiRequestLogContext(companyId, userId, Source: AiRequestSources.KnowledgeDraftOf(app.AppCode)),
            modelCandidates: model.ModelCodes,
            aiProviderId: model.AiProviderId,
            cancellationToken: cancellationToken);

        var isUnclear = false;
        var content = result.Success ? KnowledgeBaseDraftPrompt.Parse(result.Response, out isUnclear) : null;
        if (isUnclear)
            throw AppErrors.KnowledgeBaseDraftUnclear;
        if (content is null)
        {
            logger.LogWarning("Bilgi Bankası metni yazılamadı. Company={CompanyId}, App={AppCode}, Error={Error}", companyId, app.AppCode, result.Error ?? "boş cevap");
            throw AppErrors.KnowledgeBaseDraftFailed;
        }

        return new DraftKnowledgeBaseEntryResponse(content);
    }
}
