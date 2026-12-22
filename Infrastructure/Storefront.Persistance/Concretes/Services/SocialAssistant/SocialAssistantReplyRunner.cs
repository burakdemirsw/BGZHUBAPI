using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.Services;
using Application.DTOs.BackgroundJobs;
using Application.DTOs.Billing;
using Application.DTOs.PushNotification;
using Application.Services;
using Application.Services.BackgroundJobs;
using Domain.Exceptions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Storefront.Application.DTOs.Chat;
using Storefront.Application.DTOs.SocialAssistant;
using Storefront.Application.Repositories;
using Storefront.Application.Services;
using Storefront.Domain.Constants;
using Storefront.Domain.Entities;
using Storefront.Persistance.Concretes.Services.Common;

namespace Storefront.Persistance.Concretes.Services.SocialAssistant;

/// <summary>
/// Cevap bekleyen sosyal medya mesajlarını bulur: AI'ı açık hesaplarda, AI açıldıktan sonra yazan ve cevap penceresi açık
/// müşteriler. Müşteri art arda yazıyorsa ayardaki süre kadar beklenir. Her konuşma ayrı kapsamda işlenir; birinin hatası
/// diğerlerini durdurmaz. Lisansı bitmiş şirkete yazılmaz.
/// </summary>
internal sealed class SocialAssistantReplyRunner(
    IStorefrontRepository<SocialAssistantChannel> channelRepository,
    IStorefrontRepository<SocialAssistantSetting> settingRepository,
    IStorefrontRepository<SocialAssistantConversation> stateRepository,
    IEnumerable<ISocialChannel> channels,
    ISubscriptionServiceGate subscriptionGate,
    IServiceScopeFactory scopeFactory,
    ILogger<SocialAssistantReplyRunner> logger) : ISocialAssistantReplyRunner
{
    /// <inheritdoc />
    public async Task<int> RunAsync(CancellationToken cancellationToken = default)
    {
        var enabled = await channelRepository.GetWhere(c => c.IsAiEnabled && c.AiEnabledDate != null, tracking: false).ToListAsync(cancellationToken);
        if (enabled.Count == 0)
            return 0;

        var stopped = await subscriptionGate.GetStoppedCompanyIdsAsync(AppCodes.SocialAssistant, cancellationToken);
        var companyIds = enabled.Select(c => c.CompanyId).Distinct().ToList();
        // Ayarlar hiç kaydedilmemiş şirket de cevap alır: bekleme varsayılandır (ayarları işleyen de varsayılanı kullanır).
        var delays = await settingRepository
            .GetWhere(s => companyIds.Contains(s.CompanyId), tracking: false)
            .ToDictionaryAsync(s => s.CompanyId, s => s.ReplyDelaySeconds, cancellationToken);
        int DelayOf(Guid companyId) => delays.TryGetValue(companyId, out var seconds) ? seconds : SocialAssistantCodes.DefaultReplyDelaySeconds;

        var due = new List<(ISocialChannel Channel, SocialPendingConversation Pending, DateTime EnabledDate)>();
        var now = DateTime.UtcNow;
        foreach (var channel in channels)
        {
            var rows = enabled.Where(c => c.ChannelCode == channel.ChannelCode && !stopped.Contains(c.CompanyId)).ToList();
            if (rows.Count == 0)
                continue;

            var byExtension = rows.ToDictionary(r => r.CompanyExtensionId, r => r.AiEnabledDate!.Value);
            var pending = await channel.GetPendingAsync(byExtension.Keys, byExtension.Values.Min(), cancellationToken);
            var ids = pending.Select(p => p.ConversationId).ToList();
            var handled = await stateRepository
                .GetWhere(s => ids.Contains(s.Id), tracking: false)
                .ToDictionaryAsync(s => s.Id, s => s.HandledUntil, cancellationToken);

            foreach (var item in pending)
            {
                var enabledDate = byExtension[item.CompanyExtensionId];
                if (item.LastCustomerMessageDate <= enabledDate)
                    continue;
                if (handled.TryGetValue(item.ConversationId, out var until) && until >= item.LastCustomerMessageDate)
                    continue;
                if (now - item.LastCustomerMessageDate < TimeSpan.FromSeconds(DelayOf(item.CompanyId)))
                    continue;
                due.Add((channel, item, enabledDate));
            }
        }

        var answered = 0;
        foreach (var (channel, pending, enabledDate) in due)
        {
            cancellationToken.ThrowIfCancellationRequested();
            await using var scope = scopeFactory.CreateAsyncScope();
            try
            {
                var processor = scope.ServiceProvider.GetRequiredService<SocialAssistantConversationProcessor>();
                if (await processor.ProcessAsync(channel.ChannelCode, pending, enabledDate, cancellationToken))
                    answered++;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning(ex, "Sosyal medya mesajına cevap yazılamadı, sonraki çalışmada yeniden denenecek. Conversation={ConversationId}", pending.ConversationId);
            }
        }

        return answered;
    }
}

/// <summary>
/// Tek konuşmanın cevabı. Temsilci AI açıldıktan sonra yazdıysa AI o konuşmada durur (Sohbetler'deki "AI'ya devret" ile yeniden
/// açılır). Kredi biterse, konuşmanın harcama sınırı dolarsa ya da cevap birkaç denemede üretilemezse mesaj temsilciye kalır.
/// Engelli hesabın mesajlarına yazılmaz. Puan düğmesine basan müşterinin puanı kaydedilir, yalnız puan verdiyse AI'a gidilmez.
/// Sohbetten siparişin düğmelerinden birine basıldıysa adım AI'sız ilerler (<see cref="SocialAssistantOrderButtons"/>; kredi düşmez).
/// </summary>
internal sealed class SocialAssistantConversationProcessor(
    IStorefrontRepository<SocialAssistantSetting> settingRepository,
    IStorefrontRepository<SocialAssistantConversation> stateRepository,
    IStorefrontRepository<SocialAssistantBlockedAccount> blockedRepository,
    IStorefrontRepository<StorefrontWidget> widgetRepository,
    IEnumerable<ISocialChannel> channels,
    SocialAssistantEngine engine,
    SocialAssistantOrderButtons orderButtons,
    SocialMediaDownloader downloader,
    ISpeechToTextService speechToText,
    IConversationAiPauseState pauseState,
    IAiCreditService aiCreditService,
    IAiRequestLogService aiRequestLogService,
    IPushNotificationPublisher pushPublisher,
    IOptions<StorefrontChatOptions> options,
    ILogger<SocialAssistantConversationProcessor> logger)
{
    /// <summary>Müşterinin sesli mesajının saniyedeki yaklaşık boyutu (yalnız maliyet kaydı için süre tahmini).</summary>
    private const int AudioBytesPerSecond = 16000;

    /// <summary>Cevap yazıldıysa true.</summary>
    public async Task<bool> ProcessAsync(string channelCode, SocialPendingConversation pending, DateTime enabledDate, CancellationToken cancellationToken)
    {
        var channel = channels.First(c => c.ChannelCode == channelCode);
        // Ayarlar kaydedilmeden hesapta AI açıldıysa varsayılanlarla (ürünsüz) cevap verilir.
        var setting = await settingRepository.GetWhere(s => s.CompanyId == pending.CompanyId, tracking: false).FirstOrDefaultAsync(cancellationToken)
            ?? new SocialAssistantSetting { CompanyId = pending.CompanyId };
        var thread = await channel.ReadAsync(pending.ConversationId, SocialAssistantCodes.HistoryLimit, cancellationToken);
        if (thread is null || thread.Messages.Count == 0)
            return false;

        var state = await GetStateAsync(thread, channelCode, cancellationToken);
        var lastCustomer = thread.Messages.Where(m => m.Role == SocialMessageRole.Customer).Select(m => m.SentDate).DefaultIfEmpty(pending.LastCustomerMessageDate).Max();

        // Temsilci yazdıysa (panelden ya da Instagram uygulamasından) konuşma ondadır.
        var checkedFrom = state.CheckedUntil is { } checkedUntil && checkedUntil > enabledDate ? checkedUntil : enabledDate;
        var agentDates = thread.Messages.Where(m => m.Role == SocialMessageRole.Agent && m.SentDate > checkedFrom).Select(m => m.SentDate).ToList();
        if (agentDates.Count > 0)
        {
            state.CheckedUntil = agentDates.Max();
            await pauseState.PauseAsync(thread.ConversationId, cancellationToken);
        }

        // Son sözü müşteri söylemediyse (temsilci ya da asistan cevap verdi) yazılacak bir şey yok.
        var from = state.HandledUntil is { } handled && handled > enabledDate ? handled : enabledDate;
        var unanswered = thread.Messages.Where(m => m.Role == SocialMessageRole.Customer && m.SentDate > from).ToList();
        var hasQuestion = unanswered.Count > 0 && thread.Messages[^1].Role == SocialMessageRole.Customer;
        var isWindowOpen = thread.ReplyWindowEnd is not { } windowEnd || windowEnd > DateTime.UtcNow.AddMinutes(1);

        // Cevabı temsilci verecekse mesai dışında yazan müşteriye ne zaman dönüleceği söylenir (Web Sitesi AI Asistanı'ndaki gibi).
        if (await pauseState.IsPausedAsync(thread.ConversationId, cancellationToken))
            return await LeaveToAgentAsync(channel, setting, thread, state, lastCustomer, null, hasQuestion && isWindowOpen, cancellationToken);
        if (!hasQuestion)
            return await SkipAsync(state, lastCustomer, null, cancellationToken);
        if (!isWindowOpen)
            return await SkipAsync(state, lastCustomer, "Cevap süresi doldu.", cancellationToken);
        if (await IsBlockedAsync(thread, channelCode, cancellationToken))
            return await SkipAsync(state, lastCustomer, "Hesap engelli; mesaj temsilciye kaldı.", cancellationToken);
        if (ReadRating(setting, state, unanswered) is { } onlyRating && onlyRating)
            return await ThankForRatingAsync(channel, thread, state, lastCustomer, cancellationToken);
        // Düğmeye basıldıysa AI'a gidilmez (kredi gerekmez); iş yapılamazsa mesajı AI cevaplar.
        if (SocialOrderOptions.Match(state, unanswered) is { } choice)
        {
            var orderStorefront = await SocialAssistantWidgets.FindStorefrontAsync(widgetRepository, setting, cancellationToken);
            var orderWidget = SocialAssistantWidgets.Build(setting, await GetDomainAsync(setting, cancellationToken), orderStorefront);
            var tapped = await orderButtons.TryReplyAsync(
                new SocialAssistantRequest(setting, orderWidget, channel.Profile, thread, null, new Dictionary<Guid, string>(), state, orderStorefront?.Id),
                choice, cancellationToken);
            if (tapped is not null)
                return await FinishAsync(channel, setting, thread, state, lastCustomer, tapped, cancellationToken);
        }
        if (!await aiCreditService.HasCreditAsync(setting.CompanyId, AppCodes.SocialAssistant, cancellationToken))
            return await LeaveToAgentAsync(channel, setting, thread, state, lastCustomer, "AI kredisi yok.", true, cancellationToken);
        if (await IsCostLimitReachedAsync(setting, thread.ConversationId, cancellationToken))
            return await LeaveToAgentAsync(channel, setting, thread, state, lastCustomer, "Konuşmanın harcama sınırı doldu.", true, cancellationToken);

        var storefront = await SocialAssistantWidgets.FindStorefrontAsync(widgetRepository, setting, cancellationToken);
        var widget = SocialAssistantWidgets.Build(setting, await GetDomainAsync(setting, cancellationToken), storefront);
        // Fotoğraf ürün aramada ve iade / değişim talebinde (ürünün fotoğrafı) kullanılır.
        var photo = setting.IsPhotoEnabled || setting.IsOrderReturnEnabled ? await ReadPhotoAsync(unanswered, cancellationToken) : null;
        var transcripts = setting.IsVoiceEnabled
            ? await TranscribeAsync(setting.CompanyId, thread.ConversationId, thread.Messages.Where(m => m.SentDate > from).ToList(), cancellationToken)
            : new Dictionary<Guid, string>();

        var reply = await engine.ReplyAsync(
            new SocialAssistantRequest(setting, widget, channel.Profile, thread, photo, transcripts, state, storefront?.Id), cancellationToken);
        if (!reply.IsAnswered)
        {
            state.FailedAttempts++;
            state.LastError = "Cevap üretilemedi.";
            if (state.FailedAttempts >= SocialAssistantCodes.MaxReplyAttempts)
                return await SkipAsync(state, lastCustomer, "Cevap birkaç denemede üretilemedi; mesaj temsilciye kaldı.", cancellationToken);
            await stateRepository.SaveChangesAsync();
            return false;
        }

        return await FinishAsync(channel, setting, thread, state, lastCustomer, reply, cancellationToken);
    }

    /// <summary>Cevap gönderilir, yazışmanın durumu kaydedilir; asistan yetkiliye bıraktıysa bildirim gider.</summary>
    private async Task<bool> FinishAsync(
        ISocialChannel channel, SocialAssistantSetting setting, SocialThread thread, SocialAssistantConversation state, DateTime lastCustomer,
        SocialAssistantReply reply, CancellationToken cancellationToken)
    {
        await SendAsync(channel, thread.ConversationId, reply, state, cancellationToken);
        if (reply.AskRating && await SendRatingAsync(channel, setting, thread.ConversationId, cancellationToken))
            state.RatingAskedDate = DateTime.UtcNow;
        state.HandledUntil = lastCustomer;
        state.FailedAttempts = 0;
        state.LastError = null;
        state.LastReplyDate = DateTime.UtcNow;
        state.UpdatedDate = DateTime.UtcNow;
        await stateRepository.SaveChangesAsync();

        if (reply.OperatorReason is { } reason)
            await HandOverAsync(thread, reason, cancellationToken);
        return true;
    }

    /// <summary>
    /// Metin önce, kartlar sonra, sunucunun yazdığı mesaj (sipariş adımı, sepete ekle düğmeleri, özet, sonuç) en son gider. Kartlar
    /// gönderilemezse ürünlerin adı ve bağlantısı metinle yazılır; düğmeler gönderilemezse mesaj düğmesiz gider (müşteri düğmenin yazısını
    /// yazarsa yine seçim sayılır). Sunulan düğmeler yazışmanın durumuna yazılır; düğmesiz cevapta silinir.
    /// </summary>
    private async Task SendAsync(
        ISocialChannel channel, Guid conversationId, SocialAssistantReply reply, SocialAssistantConversation state, CancellationToken cancellationToken)
    {
        state.OfferedOptionsJson = null;
        state.OptionsOfferedDate = null;
        if (!string.IsNullOrWhiteSpace(reply.Text))
            await channel.SendTextAsync(conversationId, reply.Text, cancellationToken);
        await SendCardsAsync(channel, conversationId, reply, cancellationToken);
        if (reply.FollowUp is not { } followUp)
            return;

        await SendFollowUpAsync(channel, conversationId, followUp, cancellationToken);
        // Gönderilen düğmeler: seçim bundan sonra gelen mesajda aranır.
        state.OfferedOptionsJson = SocialOrderOptions.Serialize(followUp);
        state.OptionsOfferedDate = state.OfferedOptionsJson is null ? null : DateTime.UtcNow;
    }

    private async Task SendFollowUpAsync(ISocialChannel channel, Guid conversationId, SocialFollowUp followUp, CancellationToken cancellationToken)
    {
        if (followUp.Options.Count > 0)
        {
            try
            {
                await channel.SendQuickRepliesAsync(conversationId, followUp.Text, followUp.Options, cancellationToken);
                return;
            }
            catch (AppException ex)
            {
                logger.LogWarning(ex, "Hızlı cevap düğmeleri gönderilemedi, mesaj düğmesiz gidiyor. Conversation={ConversationId}", conversationId);
            }
        }
        await channel.SendTextAsync(conversationId, followUp.Text, cancellationToken);
    }

    private async Task SendCardsAsync(ISocialChannel channel, Guid conversationId, SocialAssistantReply reply, CancellationToken cancellationToken)
    {
        if (reply.Cards.Count == 0)
            return;

        try
        {
            await channel.SendProductsAsync(conversationId, reply.Cards, cancellationToken);
        }
        catch (AppException ex)
        {
            logger.LogWarning(ex, "Ürün kartları gönderilemedi, bağlantılar metinle yazılıyor. Conversation={ConversationId}", conversationId);
            var lines = reply.Cards.Select(c => string.Join(" ", new[] { c.Title, c.Subtitle, c.Url }.Where(p => !string.IsNullOrWhiteSpace(p))));
            var text = string.Join("\n", lines);
            await channel.SendTextAsync(conversationId, text.Length > channel.Profile.MaxTextLength ? text[..channel.Profile.MaxTextLength] : text, cancellationToken);
        }
    }

    /// <summary>Puan düğmeleri; gönderilemezse puan sorulmamış sayılır (cevap yine de gitmiştir).</summary>
    private async Task<bool> SendRatingAsync(ISocialChannel channel, SocialAssistantSetting setting, Guid conversationId, CancellationToken cancellationToken)
    {
        try
        {
            await channel.SendQuickRepliesAsync(conversationId, SocialAssistantRating.Question, SocialAssistantRating.Options(setting.RatingStyle), cancellationToken);
            return true;
        }
        catch (AppException ex)
        {
            logger.LogWarning(ex, "Puan düğmeleri gönderilemedi. Conversation={ConversationId}", conversationId);
            return false;
        }
    }

    /// <summary>
    /// Puan sorulduktan sonraki ilk müşteri mesajı düğmelerden biriyse puan yazışmanın durumuna kaydedilir. Dönüş: puan yoksa null;
    /// cevaplanmamış tek mesaj puansa true (AI'a gidilmez), başka mesaj da varsa false (cevap yazılır).
    /// </summary>
    private static bool? ReadRating(SocialAssistantSetting setting, SocialAssistantConversation state, IReadOnlyList<SocialThreadMessage> unanswered)
    {
        if (state.RatingAskedDate is not { } asked || (state.RatedDate is { } rated && rated >= asked))
            return null;

        var first = unanswered.FirstOrDefault(m => m.SentDate > asked);
        if (first is null || first.SentDate > asked + SocialAssistantRating.AnswerWindow
            || SocialAssistantRating.Read(setting.RatingStyle, first.Text) is not { } score)
            return null;

        state.RatingScore = score;
        state.RatedDate = first.SentDate;
        return unanswered.Count == 1;
    }

    private async Task<bool> ThankForRatingAsync(
        ISocialChannel channel, SocialThread thread, SocialAssistantConversation state, DateTime lastCustomer, CancellationToken cancellationToken)
    {
        try
        {
            await channel.SendTextAsync(thread.ConversationId, SocialAssistantRating.ThanksText, cancellationToken);
            state.LastReplyDate = DateTime.UtcNow;
        }
        catch (AppException ex)
        {
            logger.LogWarning(ex, "Puan teşekkürü gönderilemedi. Conversation={ConversationId}", thread.ConversationId);
        }
        return await SkipAsync(state, lastCustomer, null, cancellationToken);
    }

    /// <summary>Müşterinin hesabı Ayarlar → Engelli Hesaplar'da mı (kullanıcı adıyla).</summary>
    private async Task<bool> IsBlockedAsync(SocialThread thread, string channelCode, CancellationToken cancellationToken)
        => thread.CustomerUsername is { } username
           && await blockedRepository
               .GetWhere(b => b.CompanyId == thread.CompanyId && b.ChannelCode == channelCode && b.Username == username, tracking: false)
               .AnyAsync(cancellationToken);

    /// <summary>Konuşma temsilciye bırakılır: AI durur, firmaya bildirim gider.</summary>
    private async Task HandOverAsync(SocialThread thread, string reason, CancellationToken cancellationToken)
    {
        await pauseState.PauseAsync(thread.ConversationId, cancellationToken);
        try
        {
            await pushPublisher.PublishAsync(new PushNotificationMessage(
                thread.CompanyId,
                SocialAssistantPushTypes.OperatorRequested,
                "Müşteri yetkili bekliyor",
                string.Join(" · ", new[] { thread.CustomerName, reason }.Where(p => !string.IsNullOrWhiteSpace(p))),
                $"{SocialAssistantPushTypes.ConversationsUrl}?direct={thread.ConversationId}",
                $"social-operator-{thread.ConversationId:N}",
                [thread.ConversationId.ToString()]), cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Sosyal medya yetkili bildirimi gönderilemedi. Conversation={ConversationId}", thread.ConversationId);
        }
    }

    /// <summary>
    /// Mesaj temsilciye kalır. Müşteri cevap bekliyorsa (canNotify) ve mesai dışıysa mesai bilgisi gider: bir kapalı sürede bir kez,
    /// ayarda mesai saatleri kapalıysa hiç. Gönderilemezse mesaj yine temsilciye kalır.
    /// </summary>
    private async Task<bool> LeaveToAgentAsync(
        ISocialChannel channel, SocialAssistantSetting setting, SocialThread thread, SocialAssistantConversation state, DateTime lastCustomer,
        string? reason, bool canNotify, CancellationToken cancellationToken)
    {
        // Konuşma temsilcideyken önceki düğmeler geçersizdir: AI'a dönülünce eski bir düğme AI'sız iş yapmasın.
        state.OfferedOptionsJson = null;
        state.OptionsOfferedDate = null;
        var now = DateTime.UtcNow;
        var hours = canNotify ? StorefrontWorkingHours.For(SocialAssistantWidgets.Build(setting, null)) : null;
        if (hours is not null && !hours.IsOpen(now) && (state.OutOfHoursNoticeDate is not { } sent || !hours.IsSameClosedPeriod(sent, now)))
        {
            try
            {
                var text = hours.OutOfHoursText(now);
                await channel.SendTextAsync(thread.ConversationId, text.Length > channel.Profile.MaxTextLength ? text[..channel.Profile.MaxTextLength] : text, cancellationToken);
                state.OutOfHoursNoticeDate = now;
            }
            catch (AppException ex)
            {
                logger.LogWarning(ex, "Mesai dışı mesajı gönderilemedi. Conversation={ConversationId}", thread.ConversationId);
            }
        }
        return await SkipAsync(state, lastCustomer, reason, cancellationToken);
    }

    private async Task<bool> SkipAsync(SocialAssistantConversation state, DateTime lastCustomer, string? reason, CancellationToken cancellationToken)
    {
        state.HandledUntil = lastCustomer;
        state.FailedAttempts = 0;
        state.LastError = reason;
        state.UpdatedDate = DateTime.UtcNow;
        await stateRepository.SaveChangesAsync();
        return false;
    }

    private async Task<SocialAssistantConversation> GetStateAsync(SocialThread thread, string channelCode, CancellationToken cancellationToken)
    {
        var state = await stateRepository.GetWhere(s => s.Id == thread.ConversationId).FirstOrDefaultAsync(cancellationToken);
        if (state is not null)
            return state;

        var now = DateTime.UtcNow;
        state = new SocialAssistantConversation
        {
            Id = thread.ConversationId,
            CompanyId = thread.CompanyId,
            ChannelCode = channelCode,
            CreatedDate = now,
            UpdatedDate = now,
        };
        await stateRepository.AddAsync(state);
        return state;
    }

    /// <summary>Konuşmada yapay zekâya harcanan tutar ayardaki sınıra ulaştı mı (yeni cevaptan önce bakılır).</summary>
    private async Task<bool> IsCostLimitReachedAsync(SocialAssistantSetting setting, Guid conversationId, CancellationToken cancellationToken)
        => setting.MaxAiCostPerChat is { } limit
            && await aiRequestLogService.GetRecordLocalCostAsync(setting.CompanyId, conversationId, cancellationToken) >= limit;

    /// <summary>Ürün bağlantılarının sitesi: ayardaki adres, boşsa Web Sitesi AI Asistanı'nın alan adı.</summary>
    private async Task<string?> GetDomainAsync(SocialAssistantSetting setting, CancellationToken cancellationToken)
        => !string.IsNullOrWhiteSpace(setting.SiteDomain)
            ? setting.SiteDomain
            : await widgetRepository
                .GetWhere(w => w.CompanyId == setting.CompanyId, tracking: false)
                .OrderByDescending(w => setting.CompanyExtensionId != null && w.CompanyExtensionId == setting.CompanyExtensionId)
                .Select(w => w.AllowedDomains)
                .FirstOrDefaultAsync(cancellationToken);

    /// <summary>Cevaplanmamış mesajlardaki son fotoğraf (JPEG); indirilemez ya da okunamazsa null.</summary>
    private Task<byte[]?> ReadPhotoAsync(IReadOnlyList<SocialThreadMessage> unanswered, CancellationToken cancellationToken)
    {
        var url = unanswered.LastOrDefault(m => m.Attachment?.Kind == SocialAttachmentKind.Image)?.Attachment?.Url;
        return url is null ? Task.FromResult<byte[]?>(null) : downloader.ReadPhotoAsync(url, cancellationToken);
    }

    /// <summary>Cevaplanmamış sesli mesajların yazıya dökülmüş hâli; dökülemeyen mesaj listede olmaz.</summary>
    private async Task<IReadOnlyDictionary<Guid, string>> TranscribeAsync(
        Guid companyId, Guid conversationId, IReadOnlyList<SocialThreadMessage> messages, CancellationToken cancellationToken)
    {
        var result = new Dictionary<Guid, string>();
        var voices = messages.Where(m => m.Role == SocialMessageRole.Customer && m.Attachment?.Kind == SocialAttachmentKind.Audio).ToList();
        if (voices.Count == 0 || !await speechToText.IsAvailableAsync(cancellationToken))
            return result;

        foreach (var voice in voices)
        {
            var audio = await downloader.DownloadAsync(voice.Attachment!.Url, options.Value.MaxVoiceBytes, cancellationToken);
            if (audio is null)
                continue;

            var text = await speechToText.TranscribeAsync(new SpeechToTextRequest(
                audio, "voice.mp4", "audio/mp4", Math.Max(1, audio.Length / AudioBytesPerSecond),
                new AiRequestLogContext(companyId, Source: AiRequestSources.SocialAssistantVoice, SourceRecordId: conversationId)), cancellationToken);
            if (!string.IsNullOrWhiteSpace(text))
                result[voice.Id] = text.Trim();
        }
        return result;
    }
}

/// <summary>
/// Sosyal Medya AI Asistanı'nın zamanlanmış işi (dbo.BackgroundJobs: SOCIAL_ASSISTANT_REPLY). Instagram mesajlarını okuma işi
/// (INSTAGRAM_MESSAGE_POLL) yeni mesajı yazar, bu iş cevap bekleyenlere asistanın cevabını gönderir.
/// </summary>
internal sealed class SocialAssistantReplyJob(ISocialAssistantReplyRunner runner) : IScheduledJob
{
    public BackgroundJobDefinition Definition => new(
        BackgroundJobCodes.SocialAssistantReply,
        "Sosyal medya mesajlarına AI cevabı",
        "AI'ı açık Instagram hesaplarında cevap bekleyen mesajlara Sosyal Medya AI Asistanı'nın cevabını gönderir (durum: dbo.SocialAssistantConversations). Müşteri art arda yazıyorsa ayardaki süre kadar beklenir; temsilci yazdığı konuşmada AI durur.",
        IsEnabled: true,
        IntervalSeconds: 10,
        MaxParallelism: null,
        LockTimeoutSeconds: 600,
        []);

    public async Task<int?> ExecuteAsync(BackgroundJobLease lease, CancellationToken cancellationToken)
        => await runner.RunAsync(cancellationToken);
}
