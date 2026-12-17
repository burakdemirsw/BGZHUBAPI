#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.DTOs.Ai;
using Ai.Application.DTOs.AiRequestLog;
using Ai.Application.DTOs.KnowledgeBase;
using Ai.Application.Services;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Ai.Persistance.Concretes.Services.AiChatServices.FileEditing;

/// <summary>Sohbetteki dosya düzenleme işi.</summary>
/// <param name="Instructions">Her işte aynı olan kurallar.</param>
/// <param name="Task">Yapılacak iş ve dosyaların listesi.</param>
/// <param name="OnNote">Claude'un ara cümleleri oldukça bildirilir.</param>
internal sealed record AiChatFileEditJob(
    Guid CompanyId, Guid UserId, Guid ConversationId, string Instructions, string Task, IReadOnlyList<ClaudeFile> Files, Action<string> OnNote);

/// <summary>
/// Dosyayı Claude'a düzenletir: hangi model ve anahtarla çalışılacağını çözer, harcamayı loglar (krediden log kaydı düşer). AI
/// Sohbet'in modeli Claude ise o, değilse ilk aktif Claude sağlayıcısının modeli kullanılır.
/// </summary>
internal sealed class AiChatFileEditor(
    AnthropicFileEditClient client,
    IAiAppModelService appModelService,
    IAiChatContextService contextService,
    ICompanyClaudeRouter claudeRouter,
    IAiRequestLogService requestLogService,
    IOptions<AiChatLlmOptions> llmOptions,
    ILogger<AiChatFileEditor> logger)
{
    /// <param name="SharedApiKey">Bütün şirketlerin ortak anahtarı; tanımlı değilse null.</param>
    /// <param name="Route">Şirketin kendi çalışma alanı; yoksa null.</param>
    private sealed record Target(string Model, AnthropicPricing Pricing, string? SharedApiKey, ClaudeRoute? Route);

    /// <summary>Şirket için çalışacak bir Claude modeli ve anahtarı var.</summary>
    public async Task<bool> IsAvailableAsync(Guid companyId, CancellationToken cancellationToken)
        => await FindTargetAsync(companyId, cancellationToken) is not null;

    /// <summary>İşi yaptırır; iptalde hata fırlatır, diğer hatalarda başarısız sonuç döner.</summary>
    public async Task<ClaudeFileEditResult> EditAsync(AiChatFileEditJob job, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(job);

        if (await FindTargetAsync(job.CompanyId, cancellationToken) is not { } target)
            return new ClaudeFileEditResult(new AnthropicChatResult(false, "Claude modeli ya da anahtarı tanımlı değil."), [], []);

        var request = new ClaudeFileEditRequest(
            target.SharedApiKey ?? string.Empty, target.Pricing.Provider.ApiUrl, null, target.Model, job.Instructions, job.Task, job.Files, job.OnNote);
        if (target.Route is not { } route)
            return await RunAsync(job, target, request, cancellationToken);

        var result = await RunAsync(
            job, target, request with { ApiKey = route.ApiKey, BaseUrl = route.BaseUrl, WorkspaceId = route.WorkspaceId }, cancellationToken);
        // Claude şirketin çalışma alanını kabul etmezse iş ortak anahtarla yinelenir; iş başladıysa (token harcandıysa) yinelenmez
        if (target.SharedApiKey is null || result.Call.InputTokens is not null || !AnthropicAdminClient.IsWorkspaceRejected(result.Call.StatusCode))
            return result;

        result = await RunAsync(job, target, request, cancellationToken);
        if (result.Call.IsSuccess)
            await claudeRouter.MarkRejectedAsync(job.CompanyId, cancellationToken);
        return result;
    }

    private async Task<ClaudeFileEditResult> RunAsync(AiChatFileEditJob job, Target target, ClaudeFileEditRequest request, CancellationToken cancellationToken)
    {
        var result = await client.EditAsync(request, cancellationToken);
        var costUsd = result.Call.InputTokens is null ? null : target.Pricing.CalculateCostUsd(result.Call);
        await LogAsync(job, result.Call, costUsd);

        return result.Call.IsCanceled
            ? throw new OperationCanceledException(cancellationToken)
            : result with { CostUsd = costUsd };
    }

    private async Task<Target?> FindTargetAsync(Guid companyId, CancellationToken cancellationToken)
    {
        var selected = await appModelService.ResolveAsync(KnowledgeBaseApps.AiChat, companyId, cancellationToken);
        var (providerId, modelCodes) = selected is not null && AiProviderKind.Resolve(selected.ProviderName) == AiProviderKind.Anthropic
            ? (selected.AiProviderId, selected.ModelCodes)
            : await FindDefaultClaudeAsync(cancellationToken);
        if (modelCodes.Count == 0)
            return null;

        var settings = await contextService.GetProviderSettingsAsync(providerId, cancellationToken);
        var apiKey = string.IsNullOrWhiteSpace(settings.ApiKey) ? llmOptions.Value.Anthropic.ApiKey : settings.ApiKey;
        var route = await claudeRouter.FindRouteAsync(companyId, cancellationToken);
        if (string.IsNullOrWhiteSpace(apiKey) && route is null)
            return null;

        var model = modelCodes[0];
        return new Target(
            model,
            new AnthropicPricing(await contextService.FindModelAsync(providerId, model, cancellationToken), settings),
            string.IsNullOrWhiteSpace(apiKey) ? null : apiKey.Trim(),
            route);
    }

    /// <summary>İlk aktif Claude sağlayıcısı ve modelleri; yoksa modeller boştur.</summary>
    private async Task<(Guid ProviderId, IReadOnlyList<string> ModelCodes)> FindDefaultClaudeAsync(CancellationToken cancellationToken)
    {
        var providers = await contextService.GetActiveProvidersAsync(cancellationToken);
        return providers.FirstOrDefault(provider => AiProviderKind.Resolve(provider.Name) == AiProviderKind.Anthropic) is { } claude
            ? (claude.Id, await contextService.GetOrderedModelCodesAsync(claude.Id, cancellationToken: cancellationToken))
            : (Guid.Empty, []);
    }

    /// <summary>İptal edilen ve reddedilen işin token'ı da harcanmıştır, loglanır; log yazılamazsa iş bozulmaz.</summary>
    private async Task LogAsync(AiChatFileEditJob job, AnthropicChatResult call, decimal? costUsd)
    {
        try
        {
            await requestLogService.CreateAsync(new CreateAiRequestLogRequest(
                CompanyId: job.CompanyId,
                UserId: job.UserId,
                ConversationId: job.ConversationId,
                AssistantId: null,
                Endpoint: call.ApiUrl,
                Model: $"{AiProviderKind.Anthropic}:{call.Model}",
                RequestBody: call.RequestBody,
                ResponseBody: call.ResponseBody,
                StatusCode: call.StatusCode,
                IsSuccess: call.IsSuccess,
                ErrorMessage: call.Error,
                InputTokens: call.InputTokens,
                OutputTokens: call.OutputTokens,
                TotalTokens: call.InputTokens + call.OutputTokens,
                CostUsd: costUsd,
                DurationMs: call.DurationMs,
                Source: AiRequestSources.AiChatFile));
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Dosya düzenleme isteği loglanamadı. ConversationId={ConversationId}", job.ConversationId);
        }
    }
}
