#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.DTOs.Ai;
using Ai.Application.DTOs.Chat;
using Ai.Application.DTOs.KnowledgeBase;
using Ai.Application.DTOs.Message;
using Ai.Application.DTOs.Report;
using Ai.Application.Repositories;
using Ai.Application.Services;
using Ai.Domain.Entities;
using Ai.Persistance.Concretes.Services.AiChatServices.FileEditing;
using Ai.Persistance.Concretes.Services.AiChatServices.Files;
using Ai.Persistance.Concretes.Services.Reports;
using Application.DTOs.Billing;
using Domain.Entities;
using Domain.Enums;
using Domain.Exceptions;
using Extension.Application.Services.Marketplace;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using IAiCreditService = global::Application.Services.IAiCreditService;

namespace Ai.Persistance.Concretes.Services.AiChatServices;

/// <summary>
/// AI Chat orkestratörü: kaynak / model çözümleme → geçmiş ve dosyalar → cevap döngüsü (<see cref="AiChatAnswerLoop"/>) →
/// kalıcılaştırma. Yük altında: global sohbet slotu + konuşma kilidi alınır, konfigürasyon önbellekten okunur, AiMessage
/// kayıtları tek SaveChanges ile yazılır.
/// </summary>
internal sealed class AiChatService(
    IChatHistoryService chatHistoryService,
    IMessageService messageService,
    IAiMessageService aiMessageService,
    IConversationRepository conversationRepository,
    IAiChatSourceService sourceService,
    IAiChatAttachmentService attachmentService,
    IAiChatContextService contextService,
    IAiAppModelService appModelService,
    IAiAppAnswerSettingService answerSettingService,
    AiChatFileEditor fileEditor,
    IAiMemoryService memoryService,
    IAiCreditService aiCreditService,
    IAiChatConcurrencyLimiter concurrencyLimiter,
    IAiChatRunTracker runTracker,
    IChatNotificationService notificationService,
    IAiChatQueueService queueService,
    IAiChatAnswerPushQueue answerPushQueue,
    IExtensionRequestLogContextAccessor extensionRequestLogContextAccessor,
    AiChatExtensionLoader extensionLoader,
    AiChatFileContextBuilder fileContextBuilder,
    AiChatToolGapRecorder gapRecorder,
    AiChatAnswerLoop answerLoop,
    IAiReportShortcutService shortcutService,
    ILogger<AiChatService> logger) : IAiChatService
{
    private const int MaxHistoryQuestions = 10;
    private const string StoppedAnswer = "Cevap durduruldu.";

    // ══════════════════════════════════════════════════════════════════════════════
    // PUBLIC API
    // ══════════════════════════════════════════════════════════════════════════════

    /// <inheritdoc />
    public async Task<AiChatResponse> SendMessageAsync(AiChatRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        try
        {
            using var chatSlot = await concurrencyLimiter.AcquireChatSlotAsync(cancellationToken);
            using var conversationLock = await concurrencyLimiter.AcquireConversationLockAsync(request.ConversationId, cancellationToken);

            var publisher = new AiChatStepPublisher(notificationService, request.ConversationId, request.UserId, logger);
            using var run = runTracker.Begin(request.ConversationId, request.UserId, publisher.Publish, cancellationToken);

            return await ProcessTurnAsync(request, run, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "AI chat failed for conversation {ConversationId}", request.ConversationId);
            return AiChatResponse.Failure(BuildInfrastructureErrorMessage(ex));
        }
    }

    /// <inheritdoc />
    public async Task<AiChatEnqueueResponse> EnqueueMessageAsync(AiChatRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        // Konuşma isteğin şirketine ait değilse yok sayılır: AI başka şirketin verisiyle çalışmaz, log / kota karışmaz
        var conversationExists = await conversationRepository
            .GetWhere(c => c.Id == request.ConversationId && c.CompanyId == request.CompanyId, tracking: false)
            .AnyAsync(cancellationToken);

        if (!conversationExists)
            throw AppErrors.ConversationNotFound;

        // "/kısayol" AI çalıştırmaz, kredi bitmiş olsa da çalışır
        if (!AiReportCommands.TryParseMessage(request.Message, out _))
            await aiCreditService.EnsureCreditAsync(request.CompanyId, AppCodes.AiChat, cancellationToken);

        // Hatalı "/reply" komutu kuyruğa girmeden 400 alsın
        var extensions = await contextService.GetActiveExtensionsAsync(request.CompanyId, cancellationToken);
        var resolution = AiChatExtensionResolver.Resolve(request.Message, extensions);
        if (!resolution.IsSuccess)
            throw new InvalidOperationException(resolution.Error);

        var userMessage = await CreateUserMessageAsync(request with { Message = resolution.EffectiveMessage }, cancellationToken);

        await queueService.EnqueueAsync(
            new AiChatJob(request.ConversationId, request.CompanyId, request.UserId, userMessage.Id, DateTime.Now, request.Effort, request.IsVoice),
            cancellationToken);

        return new AiChatEnqueueResponse(request.ConversationId, userMessage.Id, DateTime.Now);
    }

    /// <inheritdoc />
    public Task<ProductSearchResult> SearchProductsAsync(ProductSearchRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        return Task.FromResult(new ProductSearchResult(false, "Only get_nebim_order tool is enabled for now.", null));
    }

    // ══════════════════════════════════════════════════════════════════════════════
    // TURN PIPELINE
    // ══════════════════════════════════════════════════════════════════════════════

    private async Task<AiChatResponse> ProcessTurnAsync(AiChatRequest request, IAiChatRun run, CancellationToken cancellationToken)
    {
        // Tur içindeki tüm extension HTTP çağrıları (marketplace, kargo, Nebim Integrator) ExtensionRequestLogs'a bu konuşmayla yazılır.
        using var extensionLogScope = extensionRequestLogContextAccessor.BeginConversationScope(request.ConversationId);

        var conversation = await conversationRepository
            .GetWhere(c => c.Id == request.ConversationId && c.CompanyId == request.CompanyId, tracking: false)
            .FirstOrDefaultAsync(cancellationToken);

        if (conversation is null)
            return AiChatResponse.Failure("Conversation not found.");

        // Geçmiş, bu turun kullanıcı mesajı(ları) hariç tutularak modele verilir; mesaj ayrıca eklenir.
        var history = await chatHistoryService.GetChatHistoryAsync(request.ConversationId, MaxHistoryQuestions);
        var turn = ResolveUserTurn(request, history);

        // Mesaj yalnız "/kısayol" ise kayıtlı rapor AI çalışmadan çalışır (model çağrılmaz, kredi düşmez)
        if (request.UserId is { } shortcutUserId && AiReportCommands.TryParseMessage(turn.Message, out var command))
            return await AnswerShortcutAsync(request, shortcutUserId, command, run, cancellationToken);

        var extensions = await contextService.GetActiveExtensionsAsync(request.CompanyId, cancellationToken);
        var resolution = AiChatExtensionResolver.Resolve(turn.Message, extensions);
        if (!resolution.IsSuccess)
            return AiChatResponse.Failure(resolution.Error);

        // Müşteri kaydına bağlı sohbet (ör. Sohbetler ekranındaki panel) yalnız okur, AI Sohbet'te açılsa da: müşterinin mesajı
        // soruya aktarılabildiği için içindeki bir talimat stok, fiyat ya da siparişi değiştirememeli.
        var sourceInstruction = await BuildSourceInstructionAsync(conversation, cancellationToken);
        // Aracı olmayan eklenti yalnız kullanıcı seçtiyse listeye girer
        var usableExtensions = extensionLoader.FilterUsable(extensions).Union(resolution.Selected).ToList();
        var (openExtensions, openError) = await OpenInitialExtensionsAsync(
            request, usableExtensions, resolution.Selected, turn.History, isReadOnly: sourceInstruction is not null, cancellationToken);
        if (openError is not null)
            return AiChatResponse.Failure(openError);

        // Kuyrukta beklerken kredi bitmiş olabilir
        if (!await aiCreditService.HasCreditAsync(request.CompanyId, AppCodes.AiChat, cancellationToken))
            return AiChatResponse.Failure(AppErrors.AiCreditExhausted.Message);

        // Model AI Sohbet'in AI Ayarları'ndan (şirketin seçimi → genel varsayılan → ilk aktif sağlayıcı); talimat ve
        // bilgiler Bilgi Bankası'ndan gelir.
        var model = await appModelService.ResolveAsync(KnowledgeBaseApps.AiChat, request.CompanyId, cancellationToken)
            ?? throw AppErrors.AiAppModelNotFound;
        var rules = await answerSettingService.ResolveAsync(KnowledgeBaseApps.AiChat, request.CompanyId, model, request.Effort, cancellationToken);
        // Müşteri sohbetinde internette aranmaz: soruya müşterinin mesajı ve bilgileri aktarılabilir
        var webSearch = sourceInstruction is null && rules is { IsWebSearchEnabled: true, MaxWebSearches: > 0 }
            ? new AiWebSearchLimits(rules.MaxWebSearches, rules.MaxWebPages)
            : null;

        var question = resolution.EffectiveMessage;
        var userMessageId = request.UserMessageId
            ?? (await CreateUserMessageAsync(request with { Message = question }, cancellationToken)).Id;
        var files = await fileContextBuilder.BuildAsync(
            request.ConversationId, turn.MessageIds.Count > 0 ? turn.MessageIds : [userMessageId], turn.History, cancellationToken);

        // Müşteri sohbeti yalnız okur; dosyayı yalnız Claude düzenleyebilir
        var canEditFiles = files.Files.Count > 0 && sourceInstruction is null && request.UserId is not null
            && await fileEditor.IsAvailableAsync(request.CompanyId, cancellationToken);

        // Hafıza soru başında bir kez okunur; bu soruda yazılan kayıt aracın sonucuyla modele gider
        var memories = await memoryService.GetPromptEntriesAsync(request.CompanyId, request.UserId, KnowledgeBaseApps.AiChat, cancellationToken);

        var gapScope = new AiChatToolGapScope(request.CompanyId, request.ConversationId, userMessageId, request.UserId, question);
        foreach (var extension in openExtensions.Where(extension => resolution.Selected.Contains(extension.Info)))
            await gapRecorder.RecordSelectionAsync(gapScope, extension, cancellationToken);

        var context = new AiChatAnswerContext(
            request,
            run,
            new AiChatTurnSetup(
                request.CompanyId, request.UserId, usableExtensions, resolution.Selected, files.Files, sourceInstruction, rules, webSearch, memories,
                request.IsVoice, AiChatAppsMention.IsMentioned(turn.Message), canEditFiles),
            openExtensions,
            files,
            question,
            turn.File,
            turn.FileType,
            model.AiProviderId,
            model.ModelCodes,
            new AiRequestLogContext(request.CompanyId, request.UserId, request.ConversationId, Source: AiRequestSources.AiChat),
            gapScope);

        var outcome = new AiChatAnswerOutcome();
        var isStopped = await RunUntilStoppedAsync(context, outcome, cancellationToken);
        if (outcome.Failure is not null && !isStopped)
        {
            // Ara adımlar (function_call kayıtları) hata durumunda da denetim izi için saklanır.
            await FlushAiMessagesAsync(outcome.PendingAiMessages);
            return outcome.Failure with { UserMessageId = userMessageId };
        }

        return await SaveAnswerAsync(request, userMessageId, question, outcome, new AiChatRunSummary(run.Close(), run.ElapsedMs, isStopped));
    }

    /// <summary>"/kısayol": kayıtlı raporun adımları AI'sız çalışır; cevap ve tablo her zamanki cevap gibi yazılır.</summary>
    private async Task<AiChatResponse> AnswerShortcutAsync(AiChatRequest request, Guid userId, string command, IAiChatRun run, CancellationToken cancellationToken)
    {
        var userMessageId = request.UserMessageId ?? (await CreateUserMessageAsync(request, cancellationToken)).Id;

        var stepId = run.Start(AiChatStepKinds.Tool, "Kayıtlı kısayol çalışıyor", $"/{command}");
        var answer = await shortcutService.AnswerAsync(request.CompanyId, userId, command, cancellationToken);
        run.Finish(stepId, answer.Execution is not null, answer.StepResult);

        var outcome = new AiChatAnswerOutcome();
        outcome.AcceptLocalAnswer(answer.Text);
        if (answer.Execution is { } execution)
            outcome.ToolExecutions.Add(execution);

        return await SaveAnswerAsync(request, userMessageId, $"/{command}", outcome, new AiChatRunSummary(run.Close(), run.ElapsedMs, IsStopped: false));
    }

    /// <summary>Cevabı hazırlar.</summary>
    /// <returns>Kullanıcı cevap tamamlanmadan durdurdu.</returns>
    private async Task<bool> RunUntilStoppedAsync(AiChatAnswerContext context, AiChatAnswerOutcome outcome, CancellationToken cancellationToken)
    {
        try
        {
            await answerLoop.RunAsync(context, outcome, cancellationToken);
            return outcome.Failure is not null && context.Run.IsStopRequested;
        }
        // İptal her katmanda aynı hatayla gelmez (ör. yarıda kesilen bağlantı ağ hatası verir)
        catch (Exception ex) when (context.Run.IsStopRequested && !cancellationToken.IsCancellationRequested)
        {
            logger.LogInformation("Cevap kullanıcı isteğiyle durduruldu. ConversationId={ConversationId}, Reason={Reason}", context.Request.ConversationId, ex.GetType().Name);
            return true;
        }
    }

    /// <summary>Cevabı ya da durdurulduğunu sohbete yazar.</summary>
    private async Task<AiChatResponse> SaveAnswerAsync(
        AiChatRequest request, Guid userMessageId, string question, AiChatAnswerOutcome outcome, AiChatRunSummary summary)
    {
        var answer = summary.IsStopped ? new AiChatAnswer(StoppedAnswer, []) : AiChatFollowUps.Split(outcome.FinalResponse);
        // Yarıda kalan cevabın verisi çizilmez: ne için okunduğu belli değildir
        var render = AiChatRenderPayloadBuilder.Build(
            answer.Text,
            summary.IsStopped ? [] : outcome.ToolExecutions,
            answer.FollowUpQuestions,
            AiChatChartBuilder.IsRequested(question),
            summary.IsStopped ? null : outcome.Sources,
            summary,
            // Durdurulan cevapta da gösterilir: kayıt yazılmıştır
            AiMemoryChatTool.ReadNotes(outcome.ToolExecutions));

        var assistantMessage = await messageService.CreateAsync(new CreateMessageRequest(
            ConversationId: request.ConversationId,
            MessageContent: answer.Text,
            File: null,
            FileType: null,
            Source: nameof(AiMessageSource.assistant),
            CreatedUserId: request.UserId,
            RenderPayloadJson: render.Json));

        // Durdurulan cevabın dosyası verilmez; bağlanmayan dosya gönderilmemiş ek gibi silinir
        if (!summary.IsStopped && request.UserId is { } preparedForUserId)
            await attachmentService.LinkAsync(
                preparedForUserId, request.ConversationId, assistantMessage.Id, outcome.PreparedFiles.ConvertAll(file => file.Attachment.Id));

        // Yalnız bu iki alan yazılır: kayıt sorudan önce okundu, cevap yazılırken arşivlenen sohbet arşivden çıkmamalı
        await conversationRepository
            .GetWhere(c => c.Id == request.ConversationId)
            .ExecuteUpdateAsync(set => set
                .SetProperty(c => c.LastMessageId, assistantMessage.Id)
                .SetProperty(c => c.LastMessageDate, assistantMessage.CreatedDate));

        if (!summary.IsStopped && request.UserId is { } askedByUserId)
            answerPushQueue.Enqueue(new AiChatAnswerPush(request.CompanyId, askedByUserId, request.ConversationId, assistantMessage.Id, question));

        outcome.PendingAiMessages.Add(AiChatMessageRecords.Create(
            request.ConversationId,
            nameof(AiMessageSource.assistant),
            messageText: answer.Text,
            messageId: assistantMessage.Id,
            responseId: outcome.ResponseId,
            usage: outcome.Usage));
        var savedAiMessages = await FlushAiMessagesAsync(outcome.PendingAiMessages);

        return new AiChatResponse(
            true,
            answer.Text,
            null,
            outcome.FirstModel,
            outcome.Usage.InputTokens,
            outcome.Usage.OutputTokens,
            outcome.Usage.TotalTokens,
            outcome.Usage.CostUsd,
            userMessageId,
            assistantMessage.Id,
            savedAiMessages.Count > 0 ? savedAiMessages[^1].Id : null,
            render.ResponseType,
            render.Blocks,
            render.ToolPayloads,
            render.HasImage,
            render.ImageUrl,
            render.HasExcel,
            render.ExcelUrl,
            render.Payload.FollowUpQuestions,
            render.Payload.Sources,
            summary);
    }

    // ══════════════════════════════════════════════════════════════════════════════
    // HELPERS
    // ══════════════════════════════════════════════════════════════════════════════

    /// <summary>
    /// Soru başlarken açılacak kaynakları açar. Kullanıcının seçtiği kaynak açılamazsa nedeni döner; seçilmeden açılmak
    /// istenen atlanır, gerekirse model yeniden dener ve nedeni kullanıcıya söyler.
    /// </summary>
    private async Task<(List<AiChatOpenExtension> Extensions, string? Error)> OpenInitialExtensionsAsync(
        AiChatRequest request,
        IReadOnlyList<AiChatExtensionInfo> usableExtensions,
        IReadOnlyList<AiChatExtensionInfo> selectedExtensions,
        List<ChatHistoryItem> history,
        bool isReadOnly,
        CancellationToken cancellationToken)
    {
        var openExtensions = new List<AiChatOpenExtension>();
        // Çok araçlı kaynakta önceki sorunun kullandığı araçlar baştan yüklenir; diğerlerini model gerekirse yükler
        var calledToolNames = AiChatExtensionLoader.GetCalledToolNames(history);
        foreach (var extension in extensionLoader.PickInitial(usableExtensions, selectedExtensions, history))
        {
            var (opened, error) = await extensionLoader.LoadAsync(request.CompanyId, extension, isReadOnly, calledToolNames, cancellationToken);
            if (opened is not null)
                openExtensions.Add(opened);
            else if (selectedExtensions.Contains(extension))
                return ([], error);
        }
        return (openExtensions, null);
    }

    /// <summary>Müşteri kaydına bağlı sohbetin talimatı; diğer sohbetlerde null.</summary>
    private async Task<string?> BuildSourceInstructionAsync(Conversation conversation, CancellationToken cancellationToken)
        => conversation is { SourceAppCode: { } appCode, SourceRecordId: { } recordId }
            ? AiChatInstructionBuilder.BuildSourceInstruction(
                await sourceService.FindCustomerAsync(conversation.CompanyId, new AiChatSourceRequest(appCode, recordId), cancellationToken))
            : null;

    /// <summary>
    /// Bu turda modele verilecek kullanıcı mesajını ve geçmişi belirler.
    /// Kuyruk akışında (mesaj zaten kayıtlı) son asistan yanıtından sonraki tüm kullanıcı
    /// mesajları tek tura birleştirilir; böylece debounce ile toplanan mesajlar bir kez yanıtlanır.
    /// </summary>
    private static UserTurn ResolveUserTurn(AiChatRequest request, List<ChatHistoryItem> history)
    {
        if (!request.IsMessagePersisted)
            return new UserTurn(request.Message, request.File, request.FileType, history, []);

        var lastAssistantIndex = history.FindLastIndex(item => item.ItemType == ChatHistoryItemType.Message && IsAssistantSource(item.Source));
        var pendingUserMessages = history
            .Skip(lastAssistantIndex + 1)
            .Where(item => item.ItemType == ChatHistoryItemType.Message && !IsAssistantSource(item.Source))
            .ToList();

        if (pendingUserMessages.Count == 0)
        {
            var persisted = history.FirstOrDefault(item => item.Id == request.UserMessageId);
            pendingUserMessages = persisted is null ? [] : [persisted];
        }

        if (pendingUserMessages.Count == 0)
            return new UserTurn(request.Message, request.File, request.FileType, history, []);

        var mergedText = string.Join("\n", pendingUserMessages
            .Select(item => item.MessageText)
            .Where(text => !string.IsNullOrWhiteSpace(text)));

        var lastWithFile = pendingUserMessages.LastOrDefault(item => !string.IsNullOrEmpty(item.File));
        var pendingSet = new HashSet<ChatHistoryItem>(pendingUserMessages);
        var historyForModel = history.Where(item => !pendingSet.Contains(item)).ToList();
        var messageIds = pendingUserMessages.Select(item => item.Id).OfType<Guid>().ToList();

        return new UserTurn(mergedText, lastWithFile?.File, lastWithFile?.FileType, historyForModel, messageIds);
    }

    private static bool IsAssistantSource(string? source)
        => string.Equals(source, nameof(AiMessageSource.assistant), StringComparison.OrdinalIgnoreCase);

    /// <summary>Soruyu ekli dosyalarıyla kaydeder; sohbet arşivdeyse listeye döner.</summary>
    private async Task<MessageResponse> CreateUserMessageAsync(AiChatRequest request, CancellationToken cancellationToken)
    {
        var message = await messageService.CreateAsync(new CreateMessageRequest(
            ConversationId: request.ConversationId,
            MessageContent: request.Message,
            File: request.File,
            FileType: request.FileType,
            Source: nameof(AiMessageSource.user),
            CreatedUserId: request.UserId));

        if (request is { UserId: { } userId, AttachmentIds: { Count: > 0 } attachmentIds })
            await attachmentService.LinkAsync(userId, request.ConversationId, message.Id, attachmentIds, cancellationToken);

        await conversationRepository
            .GetWhere(c => c.Id == request.ConversationId && c.IsArchived)
            .ExecuteUpdateAsync(set => set.SetProperty(c => c.IsArchived, false), cancellationToken);

        return message;
    }

    private async Task<List<AiMessageResponse>> FlushAiMessagesAsync(List<CreateAiMessageRequest> pending)
    {
        if (pending.Count == 0)
            return [];

        var saved = await aiMessageService.CreateRangeAsync(pending);
        pending.Clear();
        return saved;
    }

    private static string BuildInfrastructureErrorMessage(Exception ex)
    {
        return ex switch
        {
            HttpRequestException => "AI servisine bağlanılamadı (Ollama/API). Lütfen servis çalıştığını ve endpoint ayarlarını kontrol edin.",
            SqlException or DbUpdateException => "Uygulama veritabanına erişilemiyor. Lütfen veritabanı bağlantı ayarlarını kontrol edin.",
            _ => ex.Message
        };
    }

    /// <param name="MessageIds">Cevaplanan kayıtlı mesajlar; mesaj henüz kaydedilmediyse boş.</param>
    private sealed record UserTurn(string Message, string? File, string? FileType, List<ChatHistoryItem> History, IReadOnlyList<Guid> MessageIds);
}
