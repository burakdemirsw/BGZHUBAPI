using Application.DTOs.Billing;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.Sms;
using Extension.Application.Services.Sms;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using OrderSms.Application.DTOs;
using OrderSms.Application.Repositories;
using OrderSms.Application.Services;
using OrderSms.Domain.Constants;
using OrderSms.Domain.Entities;
using OrderSms.Domain.Exceptions;
using OrderSms.Persistance.Concretes.Services.Common;
using Statuses = OrderSms.Domain.Constants.OrderSmsCodes.MessageStatuses;

namespace OrderSms.Persistance.Concretes.Services.Dispatch;

/// <summary>
/// Tek şirketin gönderimi (kendi DI kapsamında çalışır). SMS sitenin bildirimiyle (webhook) açılır: bildirimdeki durum
/// için şirketin o sitede açtığı metin (dbo.OrderSmsTemplates) doldurulur ve SMS terminaliyle gönderilir. Aynı sipariş +
/// durum için kayıt bir kez açılır ve SMS'ten önce yazılır; böylece sonuç yazılamasa bile ikinci bir SMS gitmez.
/// Kaynağında SMS kapalı siparişe (ör. pazaryeri) kayıt açılmaz. Şirketin sessiz saatlerinde SMS gitmez, kayıt bekletilir
/// (<c>Held</c>). Takip turu saati gelen SMS'leri gönderir, kaçan / başarısız bildirimleri işler, başarısız kayıtları yeniden
/// dener, takip numarası bekleyenlere bakar. Sipariş taraması yalnız panelden elle yapılır.
/// </summary>
public sealed class OrderSmsCompanyDispatcher(
    IEnumerable<IOrderSmsOrderSource> sources,
    IOrderSmsRepository<OrderSmsProviderStatus> statusRepository,
    IOrderSmsRepository<OrderSmsTemplate> templateRepository,
    IOrderSmsRepository<OrderSmsCargoMapping> cargoMappingRepository,
    OrderSmsKnownChannelReader knownChannelReader,
    IOrderSmsRepository<OrderSmsChannelSetting> channelSettingRepository,
    IOrderSmsRepository<OrderSmsSyncState> stateRepository,
    IOrderSmsRepository<OrderSmsMessage> messageRepository,
    IOrderSmsRepository<OrderSmsWebhookEvent> webhookEventRepository,
    IOrderSmsReferenceRepository referenceRepository,
    ISmsSenderService smsSender,
    IOrderSmsPushNotifier pushNotifier,
    ILogger<OrderSmsCompanyDispatcher> logger)
{
    /// <summary>Bir turda yeniden denenecek en fazla başarısız kayıt.</summary>
    private const int MaxRetriesPerRun = 50;

    /// <summary>Sessiz saat bitince bir turda gönderilecek en fazla SMS; kalanı sonraki turlarda gider.</summary>
    private const int MaxHeldPerRun = 200;

    /// <summary>Bir turda siteden yeniden okunacak en fazla "takip numarası bekleniyor" kaydı.</summary>
    private const int MaxTrackingChecksPerRun = 20;

    /// <summary>Bir turda işlenecek en fazla bekleyen / başarısız bildirim.</summary>
    private const int MaxWebhookEventsPerRun = 100;

    /// <summary>Kargo eşlemesinin ve sipariş kaynağının "son görülme" zamanı her siparişte değil, en çok bu aralıkla yazılır.</summary>
    private static readonly TimeSpan SeenRefreshInterval = TimeSpan.FromHours(1);

    /// <summary>
    /// Takip turu: sessiz saati biten SMS'leri gönderir, kuyruğun kaçırdığı ve yeniden denenecek bildirimleri işler, başarısız
    /// SMS'leri yeniden dener, takip numarası bekleyen kayıtlara bakar ve kesin başarısız olanları telefon bildirimiyle haber
    /// verir. Sipariş taraması yapmaz.
    /// </summary>
    public async Task RunFollowUpsAsync(OrderSmsDispatchTarget target, OrderSmsDispatchOptions options, CancellationToken cancellationToken)
    {
        var source = FindSource(target.SourceProviderCode);
        if (source is null)
            return;

        var runStartedAt = DateTime.UtcNow;
        var context = await LoadContextAsync(target, options, cancellationToken);
        var counter = new RunCounter();

        // Önce bekletilenler: gecenin SMS'i siparişin yeni durumunun SMS'inden önce gitsin.
        await SendHeldAsync(context, counter, cancellationToken);
        await ProcessPendingWebhookEventsAsync(context, source, counter, cancellationToken);
        await RetryPendingAsync(context, source, counter, cancellationToken);
        await pushNotifier.NotifySendFailuresAsync(target, runStartedAt, options.MaxTryCount, cancellationToken);
    }

    /// <summary>
    /// Elle tarama (panel): önce kuyruğun kaçırdığı ve yeniden denenecek bildirimleri işler, sonra son elle taramadan bu
    /// yana durumu değişen siparişleri tarar; ulaşmayan bildirimlerin SMS'i böyle yakalanır. Site okunamazsa tarama
    /// penceresi ilerlemez (sonraki taramada aynı aralık okunur); yeniden denemeler yine yapılır.
    /// </summary>
    public async Task<OrderSmsRunResult> RunAsync(OrderSmsDispatchTarget target, OrderSmsDispatchOptions options, CancellationToken cancellationToken)
    {
        var counter = new RunCounter();
        var source = FindSource(target.SourceProviderCode);
        if (source is null)
            return counter.ToResult(target.CompanyId, OrderSmsErrors.SourceNotSupported(target.SourceProviderCode).Message);

        // Turun başı: bundan sonra denenip kesin başarısız olan SMS'ler turun sonunda toplu bildirilir.
        var runStartedAt = DateTime.UtcNow;
        var context = await LoadContextAsync(target, options, cancellationToken);

        // Bekletilenler ve bildirimler taramadan önce: eski durumun SMS'i siparişin şimdiki durumunun SMS'inden önce gitsin.
        await SendHeldAsync(context, counter, cancellationToken);
        await ProcessPendingWebhookEventsAsync(context, source, counter, cancellationToken);

        var state = await GetOrAddStateAsync(target, cancellationToken);
        var end = context.Now;
        var start = ResolveWindowStart(state, target, options, end);

        IReadOnlyList<OrderSmsSourceOrder> orders;
        try
        {
            orders = await source.GetChangedOrdersAsync(target.CompanyId, start, end, Math.Max(options.MaxOrdersPerRun, 1), cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "E-Ticaret SMS: e-ticaret sitesi okunamadı. CompanyId={CompanyId}", target.CompanyId);
            // Telefon bildirimi yalnız sorun başlarken gider; site okunamadıkça her taramada tekrarlanmaz.
            var wasFailing = state.LastRunStatus == OrderSmsCodes.SyncStatuses.Failed;
            await MarkStateAsync(state, OrderSmsCodes.SyncStatuses.Failed, ex.Message, null, 0);
            if (!wasFailing)
                await pushNotifier.NotifySourceFailedAsync(target, ex.Message, cancellationToken);
            await RetryPendingAsync(context, source, counter, cancellationToken);
            await pushNotifier.NotifySendFailuresAsync(target, runStartedAt, options.MaxTryCount, cancellationToken);
            return counter.ToResult(target.CompanyId, ex.Message);
        }

        counter.OrderCount = orders.Count;
        foreach (var order in orders)
        {
            cancellationToken.ThrowIfCancellationRequested();
            await ProcessSafeAsync(context, order, isSingleRun: false, counter, cancellationToken);
        }

        // Ticimax siparişleri durum tarihine göre değil ID'ye göre sıralar; sınıra takılan tur eksik kalmış olabilir.
        var warning = orders.Count >= options.MaxOrdersPerRun
            ? $"Bir turda en fazla {options.MaxOrdersPerRun} sipariş okunur; bu turda bazı siparişler atlanmış olabilir."
            : null;
        await MarkStateAsync(state, OrderSmsCodes.SyncStatuses.Succeeded, warning, end, orders.Count);

        await RetryPendingAsync(context, source, counter, cancellationToken);
        await pushNotifier.NotifySendFailuresAsync(target, runStartedAt, options.MaxTryCount, cancellationToken);
        return counter.ToResult(target.CompanyId, null);
    }

    /// <summary>
    /// Tek siparişi şimdiki durumuyla değerlendirir (panelden deneme). Sipariş yaşı sınırı ve sessiz saat uygulanmaz; aynı
    /// durumun SMS'i daha önce açıldıysa yine gönderilmez.
    /// </summary>
    public async Task<OrderSmsRunResult> RunSingleAsync(
        OrderSmsDispatchTarget target,
        OrderSmsDispatchOptions options,
        string orderNumber,
        CancellationToken cancellationToken)
    {
        var source = FindSource(target.SourceProviderCode)
                     ?? throw OrderSmsErrors.SourceNotSupported(target.SourceProviderCode);
        var order = await source.GetOrderAsync(target.CompanyId, orderNumber, cancellationToken: cancellationToken)
                    ?? throw OrderSmsErrors.OrderNotFound(orderNumber);

        var context = await LoadContextAsync(target, options, cancellationToken);
        var counter = new RunCounter { OrderCount = 1 };
        await ProcessSafeAsync(context, order, isSingleRun: true, counter, cancellationToken);
        return counter.ToResult(target.CompanyId, null);
    }

    /// <summary>
    /// Tek bildirimi işler (kuyruk). Sonuç bildirim kaydına yazılır; site okunamazsa kayıt başarısız olur ve takip
    /// turu yeniden dener.
    /// </summary>
    public async Task ProcessWebhookEventAsync(
        OrderSmsDispatchTarget target,
        OrderSmsDispatchOptions options,
        OrderSmsWebhookEvent webhookEvent,
        CancellationToken cancellationToken)
    {
        var source = FindSource(target.SourceProviderCode);
        if (source is null)
        {
            CompleteWebhookEvent(webhookEvent, WebhookResult.Skipped(OrderSmsErrors.SourceNotSupported(target.SourceProviderCode).Message));
            await webhookEventRepository.SaveChangesAsync();
            return;
        }

        var context = await LoadContextAsync(target, options, cancellationToken);
        await HandleWebhookEventAsync(context, source, webhookEvent, new RunCounter(), cancellationToken);
    }

    /// <summary>
    /// Kaydın metnini kayıttaki numaraya gönderir ve sonucu yazar. Deneme SMS'ten önce kaydedilir (deneme sayısı, an);
    /// SMS terminalinin hatası exception değil başarısız sonuç olarak yazılır.
    /// </summary>
    public async Task SendAsync(OrderSmsMessage message, string smsProviderCode, CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        message.TryCount++;
        message.LastTryDate = now;
        message.SmsProviderCode = smsProviderCode;
        message.StatusCode = Statuses.Sending;
        message.UpdatedDate = now;
        await messageRepository.SaveChangesAsync();

        SmsSendResult result;
        try
        {
            result = await smsSender.SendSmsAsync(message.CompanyId, AppCodes.OrderSms, message.PhoneNumber!, message.Message!, smsProviderCode, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "E-Ticaret SMS: SMS terminali çağrısı başarısız. MessageId={MessageId}", message.Id);
            result = new SmsSendResult(false, null, OrderSmsCodes.ErrorCodes.SendException, ex.Message);
        }

        message.StatusCode = result.IsSuccess ? Statuses.Sent : Statuses.Failed;
        message.SentDate = result.IsSuccess ? DateTime.UtcNow : null;
        message.ProviderMessageId = Truncate(result.ProviderMessageId, 100);
        message.ErrorCode = result.IsSuccess ? null : Truncate(result.ErrorCode ?? OrderSmsCodes.ErrorCodes.SendException, 50);
        message.ErrorMessage = result.IsSuccess ? null : Truncate(result.ErrorMessage ?? "SMS gönderilemedi.", 1000);
        message.UpdatedDate = DateTime.UtcNow;
        await messageRepository.SaveChangesAsync();
    }

    /// <summary>
    /// Bekletilen kaydı gönderen tarafa ayırır. Takip turu, elle tarama, panel ya da API'nin başka bir kopyası aynı kaydı aynı
    /// anda göndermek isteyebilir; yalnız biri true alır.
    /// </summary>
    public async Task<bool> TryClaimHeldAsync(Guid messageId, CancellationToken cancellationToken)
        => await messageRepository
            .GetWhere(m => m.Id == messageId && m.StatusCode == Statuses.Held, tracking: false)
            .ExecuteUpdateAsync(s => s.SetProperty(m => m.StatusCode, Statuses.Sending), cancellationToken) == 1;

    #region Sipariş

    private async Task ProcessSafeAsync(RunContext context, OrderSmsSourceOrder order, bool isSingleRun, RunCounter counter, CancellationToken cancellationToken)
    {
        try
        {
            counter.Add((await ProcessAsync(context, order, isSingleRun, cancellationToken)).Kind);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Tek siparişin hatası turu kesmez.
            counter.FailedCount++;
            logger.LogError(ex, "E-Ticaret SMS: sipariş işlenemedi. CompanyId={CompanyId}, OrderNumber={OrderNumber}",
                context.Target.CompanyId, order.OrderNumber);
        }
    }

    /// <summary>
    /// Siparişin durumu için SMS kaydını açar ve gönderir; sessiz saatteyse kaydı bekletir. Kayıt açılmadıysa nedeni,
    /// açıldıysa kaydın kimliği döner.
    /// </summary>
    /// <param name="isSingleRun">Panelden tek sipariş: sipariş yaşı sınırı ve sessiz saat uygulanmaz.</param>
    private async Task<OrderOutcome> ProcessAsync(RunContext context, OrderSmsSourceOrder order, bool isSingleRun, CancellationToken cancellationToken)
    {
        // Kaynak önce: SMS gitmeyecek pazaryeri siparişinin kargo firması eşleme listesine de eklenmez.
        var channel = await TouchChannelAsync(context, order);
        if (!channel.IsSmsEnabled)
            return new OrderOutcome(OrderOutcomeKind.ChannelClosed, ChannelName: channel.Name);

        await TouchCargoMappingAsync(context, order);

        var statusCode = order.ProviderStatusCode?.Trim() ?? string.Empty;
        if (!context.Statuses.TryGetValue(statusCode, out var status)
            || !context.Templates.TryGetValue(statusCode, out var template))
            return new OrderOutcome(OrderOutcomeKind.NoTemplate);

        statusCode = status.StatusCode;
        if (!isSingleRun && status.MaxOrderAgeHours is { } maxAge && order.OrderDate is { } orderDate
            && orderDate < context.Now.AddHours(-maxAge))
            return new OrderOutcome(OrderOutcomeKind.TooOld);

        var sourceId = context.Target.SourceCompanyExtensionId;
        var orderNumber = Truncate(order.OrderNumber, 100)!;
        var openedMessages = await messageRepository
            .GetWhere(m => m.SourceCompanyExtensionId == sourceId && m.OrderNumber == orderNumber, tracking: false)
            .Select(m => new { m.ProviderStatusCode, m.StatusCode })
            .ToListAsync(cancellationToken);
        if (openedMessages.Any(m => string.Equals(m.ProviderStatusCode, statusCode, StringComparison.OrdinalIgnoreCase)))
            return new OrderOutcome(OrderOutcomeKind.Duplicate);

        var now = DateTime.UtcNow;
        var message = new OrderSmsMessage
        {
            Id = Guid.NewGuid(),
            CompanyId = context.Target.CompanyId,
            SourceCompanyExtensionId = sourceId,
            OrderNumber = orderNumber,
            ExternalOrderId = Truncate(order.ExternalOrderId, 50),
            ProviderStatusCode = statusCode,
            ProviderStatusName = Truncate(status.StatusName, 100),
            ChannelKey = channel.Key,
            CustomerName = Truncate(order.CustomerName, 200),
            PhoneNumber = OrderSmsPhoneNumber.Normalize(order.PhoneNumber),
            SmsProviderCode = context.Target.SmsProviderCode,
            CreatedDate = now,
            UpdatedDate = now,
        };

        if (OrderSmsMessageRenderer.RequiresTracking(template) && string.IsNullOrWhiteSpace(order.TrackingNumber))
        {
            message.StatusCode = Statuses.WaitingTracking;
            message.LastTryDate = now;
            return await TryInsertAsync(message, cancellationToken)
                ? new OrderOutcome(OrderOutcomeKind.Waiting, message.Id)
                : new OrderOutcome(OrderOutcomeKind.Duplicate);
        }

        message.Message = Render(context, template, order, message.ProviderStatusName);

        if (message.PhoneNumber is null)
        {
            MarkPhoneMissing(message);
            return await TryInsertAsync(message, cancellationToken)
                ? new OrderOutcome(OrderOutcomeKind.Failed, message.Id)
                : new OrderOutcome(OrderOutcomeKind.Duplicate);
        }

        if (!isSingleRun)
        {
            // Sessiz saat bitmiş ama siparişin geceki SMS'i henüz gitmemişse bu da sıraya girer: müşteri sırayla okusun.
            var sendAfter = QuietEnd(context)
                            ?? (openedMessages.Any(m => m.StatusCode == Statuses.Held) ? now : (DateTime?)null);
            if (sendAfter is { } date)
            {
                Hold(message, date);
                return await TryInsertAsync(message, cancellationToken)
                    ? new OrderOutcome(OrderOutcomeKind.Held, message.Id)
                    : new OrderOutcome(OrderOutcomeKind.Duplicate);
            }
        }

        message.StatusCode = Statuses.Sending;
        if (!await TryInsertAsync(message, cancellationToken))
            return new OrderOutcome(OrderOutcomeKind.Duplicate);

        await SendAsync(message, context.Target.SmsProviderCode, cancellationToken);
        return new OrderOutcome(message.StatusCode == Statuses.Sent ? OrderOutcomeKind.Sent : OrderOutcomeKind.Failed, message.Id);
    }

    /// <summary>
    /// Kaydı açar. Aynı sipariş + durum için başka bir akış (ör. elle tarama ile bildirim aynı anda) kaydı önce açtıysa
    /// tekil indeks reddeder; bu durumda kayıt bırakılır ve false döner.
    /// </summary>
    private async Task<bool> TryInsertAsync(OrderSmsMessage message, CancellationToken cancellationToken)
    {
        await messageRepository.AddAsync(message);
        try
        {
            await messageRepository.SaveChangesAsync();
            return true;
        }
        catch (DbUpdateException)
        {
            // Eklenmiş durumdaki kayıt izlemeden çıkarılır; sonraki kayıtlarda yeniden yazılmaya çalışılmaz.
            messageRepository.Remove(message);

            var exists = await messageRepository
                .GetWhere(m => m.SourceCompanyExtensionId == message.SourceCompanyExtensionId
                               && m.OrderNumber == message.OrderNumber
                               && m.ProviderStatusCode == message.ProviderStatusCode, tracking: false)
                .AnyAsync(cancellationToken);
            if (exists)
                return false;

            throw;
        }
    }

    private static void MarkPhoneMissing(OrderSmsMessage message)
    {
        message.StatusCode = Statuses.Failed;
        message.ErrorCode = OrderSmsCodes.ErrorCodes.PhoneMissing;
        message.ErrorMessage = "Siparişte geçerli bir cep telefonu yok; SMS gönderilmedi.";
    }

    #endregion

    #region Bildirim (webhook)

    /// <summary>
    /// Kuyruğun işleyemediği (uygulama yeniden başladı, kuyruk doldu) bekleyen bildirimleri ve siteden okunamadığı için
    /// başarısız olan bildirimleri işler. Hata turu durdurmaz.
    /// </summary>
    private async Task ProcessPendingWebhookEventsAsync(RunContext context, IOrderSmsOrderSource source, RunCounter counter, CancellationToken cancellationToken)
    {
        try
        {
            var options = context.Options;
            var companyId = context.Target.CompanyId;
            var pendingBefore = context.Now.AddMinutes(-OrderSmsCodes.Webhook.PendingGraceMinutes);
            var retryBefore = context.Now.AddMinutes(-Math.Max(options.RetryDelayMinutes, 1));
            var maxTry = Math.Max(options.MaxTryCount, 1);

            var events = await webhookEventRepository
                .GetWhere(e => e.CompanyId == companyId
                               && ((e.StatusCode == OrderSmsCodes.WebhookEventStatuses.Pending && e.CreatedDate <= pendingBefore)
                                   || (e.StatusCode == OrderSmsCodes.WebhookEventStatuses.Failed && e.TryCount < maxTry && e.LastTryDate <= retryBefore)))
                .OrderBy(e => e.CreatedDate)
                .Take(MaxWebhookEventsPerRun)
                .ToListAsync(cancellationToken);

            foreach (var webhookEvent in events)
            {
                cancellationToken.ThrowIfCancellationRequested();
                await HandleWebhookEventAsync(context, source, webhookEvent, counter, cancellationToken);
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "E-Ticaret SMS: bekleyen bildirimler işlenemedi. CompanyId={CompanyId}", context.Target.CompanyId);
        }
    }

    /// <summary>Bildirimi değerlendirir ve sonucunu kayda yazar; değerlendirme hatası bildirimi başarısız yapar.</summary>
    private async Task HandleWebhookEventAsync(
        RunContext context,
        IOrderSmsOrderSource source,
        OrderSmsWebhookEvent webhookEvent,
        RunCounter counter,
        CancellationToken cancellationToken)
    {
        webhookEvent.TryCount++;
        webhookEvent.LastTryDate = DateTime.UtcNow;

        WebhookResult result;
        try
        {
            result = await EvaluateWebhookEventAsync(context, source, webhookEvent, counter, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "E-Ticaret SMS: bildirim işlenemedi. EventId={EventId}, OrderNumber={OrderNumber}",
                webhookEvent.Id, webhookEvent.OrderNumber);
            result = WebhookResult.Failed($"Bildirim işlenemedi: {ex.Message}");
        }

        CompleteWebhookEvent(webhookEvent, result);
        await webhookEventRepository.SaveChangesAsync();
    }

    /// <summary>
    /// Bildirimdeki durumun açık metni yoksa site hiç okunmaz. Sipariş siteden okunur (alıcı telefonu, kargo ve takip
    /// numarası bildirimde yok); SMS bildirimdeki durumla açılır, böylece art arda değişen durumların her biri kendi SMS'ini
    /// alır. Bildirim ya da sipariş hâlâ bu durumdaysa durum değişikliği geriye bakma süresinden eskiyse SMS gitmez.
    /// </summary>
    private async Task<WebhookResult> EvaluateWebhookEventAsync(
        RunContext context,
        IOrderSmsOrderSource source,
        OrderSmsWebhookEvent webhookEvent,
        RunCounter counter,
        CancellationToken cancellationToken)
    {
        var target = context.Target;
        if (webhookEvent.SourceCompanyExtensionId != target.SourceCompanyExtensionId)
            return WebhookResult.Skipped("Bildirim geldikten sonra ayarlarda başka e-ticaret sitesi seçildi; SMS gönderilmedi.");

        if (target.ActivatedDate is { } activated && webhookEvent.CreatedDate < activated)
            return WebhookResult.Skipped("Bildirim uygulama açılmadan önce geldi; SMS gönderilmedi.");

        var lookbackHours = Math.Max(target.LookbackHours, 1);
        var lookbackStart = context.Now.AddHours(-lookbackHours);
        if (webhookEvent.CreatedDate < lookbackStart)
            return WebhookResult.Skipped($"Bildirim {lookbackHours} saatlik geriye bakma süresinden eski; SMS gönderilmedi.");

        var statusCode = webhookEvent.ProviderStatusCode.Trim();
        OrderSmsSourceOrder? order = null;
        var isStatusRead = statusCode.Length == 0;
        if (isStatusRead)
        {
            // Yeni sipariş bildiriminde durum gelmediyse siparişin sitedeki durumu bildirimin durumu olur.
            order = await source.GetOrderAsync(target.CompanyId, webhookEvent.OrderNumber, webhookEvent.ExternalOrderId, cancellationToken);
            if (order is null)
                return WebhookResult.Skipped("Sipariş e-ticaret sitesinde bulunamadı; SMS gönderilmedi.");

            statusCode = Truncate(order.ProviderStatusCode, 50) ?? string.Empty;
            webhookEvent.ProviderStatusCode = statusCode;
        }

        if (!context.Statuses.TryGetValue(statusCode, out var status))
            return WebhookResult.Skipped($"Bilinmeyen sipariş durumu ({statusCode}); SMS gönderilmedi.");

        // Telefon bildirimi SMS'ten bağımsızdır (durumun metni kapalı olsa da gider); yeniden denemede tekrarlanmaz.
        if (webhookEvent.TryCount == 1 || isStatusRead)
            await pushNotifier.NotifyStatusChangedAsync(target, webhookEvent, context.Statuses, cancellationToken);

        if (!context.Templates.ContainsKey(status.StatusCode))
            return WebhookResult.Skipped($"{status.StatusName} durumu için SMS kapalı.");

        order ??= await source.GetOrderAsync(target.CompanyId, webhookEvent.OrderNumber, webhookEvent.ExternalOrderId, cancellationToken);
        if (order is null)
            return WebhookResult.Skipped("Sipariş e-ticaret sitesinde bulunamadı; SMS gönderilmedi.");

        if (string.Equals(order.ProviderStatusCode, status.StatusCode, StringComparison.OrdinalIgnoreCase)
            && order.StatusChangedDate is { } changed && changed < lookbackStart)
            return WebhookResult.Skipped($"Durum değişikliği {lookbackHours} saatlik geriye bakma süresinden eski; SMS gönderilmedi.");

        var outcome = await ProcessAsync(context, order with { ProviderStatusCode = status.StatusCode }, isSingleRun: false, cancellationToken);
        counter.Add(outcome.Kind);

        return outcome.Kind switch
        {
            OrderOutcomeKind.Sent => WebhookResult.Processed("SMS gönderildi.", outcome.MessageId),
            OrderOutcomeKind.Failed => WebhookResult.Processed("SMS gönderilemedi; nedeni Gönderim Kayıtları'nda.", outcome.MessageId),
            OrderOutcomeKind.Waiting => WebhookResult.Processed("Takip numarası bekleniyor; numara gelince SMS gider.", outcome.MessageId),
            OrderOutcomeKind.Held => WebhookResult.Processed("Sessiz saat; SMS bekletildi, saati gelince gider.", outcome.MessageId),
            OrderOutcomeKind.ChannelClosed => WebhookResult.Skipped($"{outcome.ChannelName}: bu sipariş kaynağına SMS kapalı."),
            OrderOutcomeKind.TooOld => WebhookResult.Skipped($"Sipariş, {status.StatusName} SMS'i için belirlenen süreden eski; SMS gönderilmedi."),
            OrderOutcomeKind.Duplicate => WebhookResult.Skipped("Bu sipariş durumu için SMS daha önce açıldı."),
            _ => WebhookResult.Skipped($"{status.StatusName} durumu için SMS kapalı."),
        };
    }

    private static void CompleteWebhookEvent(OrderSmsWebhookEvent webhookEvent, WebhookResult result)
    {
        var now = DateTime.UtcNow;
        webhookEvent.StatusCode = result.StatusCode;
        webhookEvent.ResultMessage = Truncate(result.Message, 500);
        webhookEvent.OrderSmsMessageId = result.MessageId ?? webhookEvent.OrderSmsMessageId;
        webhookEvent.ProcessedDate = result.StatusCode == OrderSmsCodes.WebhookEventStatuses.Failed ? null : now;
        webhookEvent.UpdatedDate = now;
    }

    #endregion

    #region Sessiz saat

    /// <summary>
    /// Sessiz saati biten SMS'leri açıldıkları sırayla gönderir. Sessiz saat sürüyorsa yalnız kayıtların saatini tazeler
    /// (şirket aralığı değiştirmiş olabilir). Uygulama kapalı kaldığı için geciken, metni ya da sipariş kaynağı sonradan
    /// kapatılan SMS gönderilmez.
    /// </summary>
    private async Task SendHeldAsync(RunContext context, RunCounter counter, CancellationToken cancellationToken)
    {
        try
        {
            var companyId = context.Target.CompanyId;
            var sourceId = context.Target.SourceCompanyExtensionId;
            var held = messageRepository.GetWhere(m => m.CompanyId == companyId
                                                       && m.SourceCompanyExtensionId == sourceId
                                                       && m.StatusCode == Statuses.Held);

            if (QuietEnd(context) is { } quietEnd)
            {
                await held
                    .Where(m => m.SendAfterDate != quietEnd)
                    .ExecuteUpdateAsync(s => s.SetProperty(m => m.SendAfterDate, quietEnd), cancellationToken);
                return;
            }

            var messages = await held.OrderBy(m => m.CreatedDate).Take(MaxHeldPerRun).ToListAsync(cancellationToken);
            foreach (var message in messages)
            {
                cancellationToken.ThrowIfCancellationRequested();

                // Uzun süren turda yeni sessiz saat başladıysa kalanı bekler.
                if (QuietEnd(context) is not null)
                    return;

                if (IsHoldExpired(context, message))
                {
                    Fail(message, OrderSmsCodes.ErrorCodes.HoldExpired,
                        "SMS saati geldiğinde gönderilemedi (uygulama bu arada kapatıldı); geç kalan SMS gitmez.");
                    await messageRepository.SaveChangesAsync();
                    counter.FailedCount++;
                    continue;
                }

                if (await FailIfClosedAsync(context, message))
                    continue;

                if (!await TryClaimHeldAsync(message.Id, cancellationToken))
                    continue;

                await SendAsync(message, context.Target.SmsProviderCode, cancellationToken);
                counter.Add(message.StatusCode == Statuses.Sent ? OrderOutcomeKind.Sent : OrderOutcomeKind.Failed);
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "E-Ticaret SMS: sessiz saatte bekleyen SMS'ler gönderilemedi. CompanyId={CompanyId}", context.Target.CompanyId);
        }
    }

    /// <summary>Uygulama bu arada kapatılıp açıldıysa ya da gönderim zamanı geriye bakma süresinden eskiyse SMS geç kalmıştır.</summary>
    private static bool IsHoldExpired(RunContext context, OrderSmsMessage message)
        => (context.Target.ActivatedDate is { } activated && message.CreatedDate < activated)
           || (message.SendAfterDate ?? message.CreatedDate) < context.Now.AddHours(-Math.Max(context.Target.LookbackHours, 1));

    /// <summary>Şu an sessiz saatteyse biteceği an (UTC), değilse null.</summary>
    private static DateTime? QuietEnd(RunContext context) => OrderSmsTime.QuietEndUtc(context.Target.QuietHours);

    private static void Hold(OrderSmsMessage message, DateTime sendAfter)
    {
        message.StatusCode = Statuses.Held;
        message.SendAfterDate = sendAfter;
        message.ErrorCode = null;
        message.ErrorMessage = null;
        message.UpdatedDate = DateTime.UtcNow;
    }

    /// <summary>Daha önce açılmış kaydı gönderir; sessiz saatteyse bekletir.</summary>
    private async Task SendOrHoldAsync(RunContext context, OrderSmsMessage message, RunCounter counter, CancellationToken cancellationToken)
    {
        if (QuietEnd(context) is { } quietEnd)
        {
            Hold(message, quietEnd);
            await messageRepository.SaveChangesAsync();
            counter.Add(OrderOutcomeKind.Held);
            return;
        }

        await SendAsync(message, context.Target.SmsProviderCode, cancellationToken);
        counter.RetriedCount++;
        counter.Add(message.StatusCode == Statuses.Sent ? OrderOutcomeKind.Sent : OrderOutcomeKind.Failed);
    }

    #endregion

    #region Yeniden deneme ve takip numarası bekleyenler

    private async Task RetryPendingAsync(RunContext context, IOrderSmsOrderSource source, RunCounter counter, CancellationToken cancellationToken)
    {
        try
        {
            await RetryFailedAsync(context, counter, cancellationToken);
            await CheckWaitingTrackingAsync(context, source, counter, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "E-Ticaret SMS: yeniden deneme turu tamamlanamadı. CompanyId={CompanyId}", context.Target.CompanyId);
        }
    }

    /// <summary>
    /// Başarısız kayıtları kayıttaki metin ve numarayla yeniden gönderir. Numarası olmayan, takip süresi dolan ya da
    /// deneme hakkı biten kayıt; metni kapatılmış durum, SMS'i kapatılmış sipariş kaynağı ve geriye bakma süresinden
    /// (LookbackHours; bekletilen kayıtta gönderim anından başlar) eski kayıt yeniden denenmez.
    /// </summary>
    private async Task RetryFailedAsync(RunContext context, RunCounter counter, CancellationToken cancellationToken)
    {
        var options = context.Options;
        var sourceId = context.Target.SourceCompanyExtensionId;
        var retryBefore = context.Now.AddMinutes(-Math.Max(options.RetryDelayMinutes, 1));
        var oldest = context.Now.AddHours(-Math.Max(context.Target.LookbackHours, 1));
        var maxTry = Math.Max(options.MaxTryCount, 1);

        var failed = await messageRepository
            .GetWhere(m => m.SourceCompanyExtensionId == sourceId
                           && m.StatusCode == Statuses.Failed
                           && m.TryCount < maxTry
                           && m.ErrorCode != OrderSmsCodes.ErrorCodes.PhoneMissing
                           && m.ErrorCode != OrderSmsCodes.ErrorCodes.TrackingTimeout
                           && m.ErrorCode != OrderSmsCodes.ErrorCodes.TemplateDisabled
                           && m.ErrorCode != OrderSmsCodes.ErrorCodes.ChannelDisabled
                           && m.ErrorCode != OrderSmsCodes.ErrorCodes.HoldExpired
                           && m.Message != null
                           && m.PhoneNumber != null
                           && m.LastTryDate <= retryBefore
                           && (m.SendAfterDate ?? m.CreatedDate) >= oldest)
            .OrderBy(m => m.LastTryDate)
            .Take(MaxRetriesPerRun)
            .ToListAsync(cancellationToken);

        foreach (var message in failed)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!context.Templates.ContainsKey(message.ProviderStatusCode))
                continue;
            if (message.ChannelKey is { } channelKey && !ResolveChannel(context, channelKey, null).IsSmsEnabled)
                continue;

            await SendOrHoldAsync(context, message, counter, cancellationToken);
        }
    }

    /// <summary>
    /// Takip numarası bekleyen kayıtların siparişini siteden yeniden okur; numara geldiyse metni doldurup gönderir.
    /// Bekleme süresi (TrackingWaitHours) dolan kayıt başarısız olur.
    /// </summary>
    private async Task CheckWaitingTrackingAsync(RunContext context, IOrderSmsOrderSource source, RunCounter counter, CancellationToken cancellationToken)
    {
        var options = context.Options;
        var sourceId = context.Target.SourceCompanyExtensionId;
        var checkBefore = context.Now.AddMinutes(-Math.Max(options.RetryDelayMinutes, 1));
        var timeoutBefore = context.Now.AddHours(-Math.Max(options.TrackingWaitHours, 1));

        var waiting = await messageRepository
            .GetWhere(m => m.SourceCompanyExtensionId == sourceId
                           && m.StatusCode == Statuses.WaitingTracking
                           && (m.LastTryDate == null || m.LastTryDate <= checkBefore || m.CreatedDate < timeoutBefore))
            .OrderBy(m => m.LastTryDate)
            .Take(MaxTrackingChecksPerRun)
            .ToListAsync(cancellationToken);

        foreach (var message in waiting)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var now = DateTime.UtcNow;

            if (message.CreatedDate < timeoutBefore)
            {
                Fail(message, OrderSmsCodes.ErrorCodes.TrackingTimeout,
                    $"Takip numarası {options.TrackingWaitHours} saat içinde gelmedi; SMS gönderilmedi.");
                await messageRepository.SaveChangesAsync();
                counter.FailedCount++;
                continue;
            }

            if (await FailIfClosedAsync(context, message))
                continue;

            var template = context.Templates[message.ProviderStatusCode];

            OrderSmsSourceOrder? order;
            try
            {
                order = await source.GetOrderAsync(context.Target.CompanyId, message.OrderNumber, message.ExternalOrderId, cancellationToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning(ex, "E-Ticaret SMS: takip numarası için sipariş okunamadı. MessageId={MessageId}", message.Id);
                order = null;
            }

            message.LastTryDate = now;
            message.UpdatedDate = now;

            if (order is null || string.IsNullOrWhiteSpace(order.TrackingNumber))
            {
                await messageRepository.SaveChangesAsync();
                continue;
            }

            await TouchCargoMappingAsync(context, order);
            message.Message = Render(context, template, order, message.ProviderStatusName);
            message.PhoneNumber ??= OrderSmsPhoneNumber.Normalize(order.PhoneNumber);
            message.CustomerName ??= Truncate(order.CustomerName, 200);

            if (message.PhoneNumber is null)
            {
                MarkPhoneMissing(message);
                await messageRepository.SaveChangesAsync();
                counter.FailedCount++;
                continue;
            }

            await SendOrHoldAsync(context, message, counter, cancellationToken);
        }
    }

    /// <summary>
    /// Bekleyen kaydın durum metni ya da sipariş kaynağı (kayıt açılırken yazıldı) sonradan kapatıldıysa beklemeye gerek
    /// kalmaz: kayıt başarısız olur ve true döner.
    /// </summary>
    private async Task<bool> FailIfClosedAsync(RunContext context, OrderSmsMessage message)
    {
        if (!context.Templates.ContainsKey(message.ProviderStatusCode))
            Fail(message, OrderSmsCodes.ErrorCodes.TemplateDisabled, "Bu sipariş durumunun SMS metni kapatıldı; SMS gönderilmedi.");
        else if (message.ChannelKey is { } channelKey && ResolveChannel(context, channelKey, null) is { IsSmsEnabled: false } closed)
            Fail(message, OrderSmsCodes.ErrorCodes.ChannelDisabled, $"{closed.Name}: bu sipariş kaynağına SMS kapatıldı; SMS gönderilmedi.");
        else
            return false;

        await messageRepository.SaveChangesAsync();
        return true;
    }

    private static void Fail(OrderSmsMessage message, string errorCode, string errorMessage)
    {
        message.StatusCode = Statuses.Failed;
        message.ErrorCode = errorCode;
        message.ErrorMessage = errorMessage;
        message.UpdatedDate = DateTime.UtcNow;
    }

    #endregion

    #region Sipariş kaynağı

    private static OrderSmsChannel ResolveChannel(RunContext context, string key, string? name)
        => OrderSmsChannelList.Resolve(key, name, context.Channels.GetValueOrDefault(key), context.ChannelSettings.GetValueOrDefault(key));

    /// <summary>
    /// Siparişin kaynağını bulur. İlk kez görülen kaynak için karar verilmemiş satır açar (panelde görünür, bilinmeyen
    /// kaynakta SMS kapalıdır); varsa son görülme anını tazeler.
    /// </summary>
    private async Task<OrderSmsChannel> TouchChannelAsync(RunContext context, OrderSmsSourceOrder order)
    {
        var key = OrderSmsChannelKey.Normalize(order.ChannelName);
        var name = Truncate(order.ChannelName, OrderSmsChannelKey.MaxLength);
        var now = DateTime.UtcNow;

        if (context.ChannelSettings.TryGetValue(key, out var setting))
        {
            if (setting.LastSeenDate is null || setting.LastSeenDate < now - SeenRefreshInterval)
            {
                setting.LastSeenDate = now;
                setting.UpdatedDate = now;
                await channelSettingRepository.SaveChangesAsync();
            }

            return ResolveChannel(context, key, name);
        }

        setting = new OrderSmsChannelSetting
        {
            Id = Guid.NewGuid(),
            CompanyId = context.Target.CompanyId,
            SourceCompanyExtensionId = context.Target.SourceCompanyExtensionId,
            ChannelKey = key,
            ChannelName = name ?? key,
            LastSeenDate = now,
            CreatedDate = now,
            UpdatedDate = now,
        };

        await channelSettingRepository.AddAsync(setting);
        try
        {
            await channelSettingRepository.SaveChangesAsync();
            context.ChannelSettings[key] = setting;
        }
        catch (DbUpdateException ex)
        {
            // Aynı anda başka bildirim ya da panel açtıysa o satır okunur: şirketin kararı orada olabilir.
            channelSettingRepository.Remove(setting);
            logger.LogDebug(ex, "E-Ticaret SMS: sipariş kaynağı açılamadı. Key={Key}", key);

            var sourceId = context.Target.SourceCompanyExtensionId;
            var existing = await channelSettingRepository
                .GetWhere(s => s.SourceCompanyExtensionId == sourceId && s.ChannelKey == key)
                .FirstOrDefaultAsync();
            if (existing is not null)
                context.ChannelSettings[key] = existing;
        }

        return ResolveChannel(context, key, name);
    }

    #endregion

    #region Kargo eşlemesi ve metin

    /// <summary>
    /// Siparişteki kargo firması eşleme listesinde yoksa eşlenmemiş satır açar (panelde uygulamadaki kargo seçilir);
    /// varsa son görülme anını tazeler.
    /// </summary>
    private async Task TouchCargoMappingAsync(RunContext context, OrderSmsSourceOrder order)
    {
        var code = Truncate(order.CargoCode, 50);
        if (code is null)
            return;

        var name = Truncate(order.CargoName, 150) ?? code;
        var now = DateTime.UtcNow;

        if (context.CargoMappings.TryGetValue(code, out var mapping))
        {
            var isStale = mapping.LastSeenDate is null || mapping.LastSeenDate < now - SeenRefreshInterval;
            var isRenamed = !string.Equals(mapping.ExternalCargoName, name, StringComparison.Ordinal) && order.CargoName is not null;
            if (!isStale && !isRenamed)
                return;

            mapping.LastSeenDate = now;
            if (isRenamed)
                mapping.ExternalCargoName = name;
            mapping.UpdatedDate = now;
            await cargoMappingRepository.SaveChangesAsync();
            return;
        }

        mapping = new OrderSmsCargoMapping
        {
            Id = Guid.NewGuid(),
            CompanyId = context.Target.CompanyId,
            SourceCompanyExtensionId = context.Target.SourceCompanyExtensionId,
            ExternalCargoCode = code,
            ExternalCargoName = name,
            IsAutoCreated = true,
            LastSeenDate = now,
            CreatedDate = now,
            UpdatedDate = now,
        };

        await cargoMappingRepository.AddAsync(mapping);
        try
        {
            await cargoMappingRepository.SaveChangesAsync();
            context.CargoMappings[code] = mapping;
        }
        catch (DbUpdateException ex)
        {
            // Aynı anda başka tur açtıysa sorun yok; satır bir sonraki turda okunur.
            cargoMappingRepository.Remove(mapping);
            logger.LogDebug(ex, "E-Ticaret SMS: kargo eşlemesi açılamadı. Code={Code}", code);
        }
    }

    /// <summary>
    /// Metni doldurur. Kargo adı eşlemedeki uygulama kargosundan, yoksa sitenin adından; takip linki siteden, site
    /// vermediyse eşlemedeki şablondan gelir.
    /// </summary>
    private static string Render(RunContext context, string template, OrderSmsSourceOrder order, string? statusName)
    {
        string? cargoName = order.CargoName;
        string? trackingUrl = order.TrackingUrl;

        if (order.CargoCode is { } code && context.CargoMappings.TryGetValue(code.Trim(), out var mapping))
        {
            if (mapping.CargoExtensionId is { } cargoId && context.CargoNames.TryGetValue(cargoId, out var appCargoName))
                cargoName = appCargoName;

            if (string.IsNullOrWhiteSpace(trackingUrl)
                && !string.IsNullOrWhiteSpace(mapping.TrackingUrlTemplate)
                && !string.IsNullOrWhiteSpace(order.TrackingNumber))
            {
                trackingUrl = mapping.TrackingUrlTemplate.Replace(
                    OrderSmsCodes.Placeholders.TrackingNumber, Uri.EscapeDataString(order.TrackingNumber.Trim()), StringComparison.Ordinal);
            }
        }

        return OrderSmsMessageRenderer.Render(template, new OrderSmsRenderValues(
            order.CustomerName,
            order.OrderNumber,
            order.OrderDate,
            order.TotalAmount,
            order.CurrencyCode,
            cargoName,
            order.TrackingNumber,
            trackingUrl,
            statusName ?? order.ProviderStatusName,
            context.BrandName));
    }

    #endregion

    #region Bağlam ve tarama durumu

    private IOrderSmsOrderSource? FindSource(string providerCode)
        => sources.FirstOrDefault(s => string.Equals(s.ProviderCode, providerCode, StringComparison.Ordinal));

    private async Task<RunContext> LoadContextAsync(OrderSmsDispatchTarget target, OrderSmsDispatchOptions options, CancellationToken cancellationToken)
    {
        var statuses = await statusRepository
            .GetWhere(s => s.IsActive && s.ProviderCode == target.SourceProviderCode, tracking: false)
            .ToDictionaryAsync(s => s.StatusCode, StringComparer.OrdinalIgnoreCase, cancellationToken);

        // Metinler siteye bağlıdır: ayarda seçili sitenin açık metinleri.
        var templates = await templateRepository
            .GetWhere(t => t.CompanyId == target.CompanyId && t.SourceCompanyExtensionId == target.SourceCompanyExtensionId && t.IsActive, tracking: false)
            .ToDictionaryAsync(t => t.ProviderStatusCode, t => t.Template, StringComparer.OrdinalIgnoreCase, cancellationToken);

        // Eşlemeler izlenir: son görülme anı ve kendiliğinden açılan satırlar aynı bağlamdan yazılır.
        var cargoMappings = await cargoMappingRepository
            .GetWhere(c => c.SourceCompanyExtensionId == target.SourceCompanyExtensionId)
            .ToDictionaryAsync(c => c.ExternalCargoCode, StringComparer.OrdinalIgnoreCase, cancellationToken);

        var channels = (await knownChannelReader.GetAsync(target.SourceProviderCode, target.SourceCompanyExtensionId, cancellationToken))
            .ToDictionary(c => c.ChannelKey, StringComparer.OrdinalIgnoreCase);

        // Kaynak satırları da izlenir (son görülme anı, ilk kez görülen kaynaklar).
        var channelSettings = await channelSettingRepository
            .GetWhere(c => c.SourceCompanyExtensionId == target.SourceCompanyExtensionId)
            .ToDictionaryAsync(c => c.ChannelKey, StringComparer.OrdinalIgnoreCase, cancellationToken);

        var cargoIds = cargoMappings.Values
            .Where(c => c.CargoExtensionId.HasValue)
            .Select(c => c.CargoExtensionId!.Value)
            .Distinct()
            .ToList();

        return new RunContext(
            target,
            options,
            statuses,
            templates,
            channels,
            channelSettings,
            cargoMappings,
            await referenceRepository.GetExtensionNamesAsync(cargoIds, cancellationToken),
            await referenceRepository.GetCompanyNameAsync(target.CompanyId, cancellationToken),
            DateTime.UtcNow);
    }

    /// <summary>
    /// Elle taramanın pencere başı: son başarılı taramanın sonu (yoksa uygulamanın açıldığı an), örtüşme payı kadar geri. Uygulamanın açıldığı
    /// andan ve şirketin geriye bakma süresinden (LookbackHours) daha geriye gidilmez; böylece açılmadan önceki ya da uzun kesintideki durum
    /// değişikliklerine toplu SMS gitmez.
    /// </summary>
    private static DateTime ResolveWindowStart(OrderSmsSyncState state, OrderSmsDispatchTarget target, OrderSmsDispatchOptions options, DateTime end)
    {
        var start = state.LastSyncedDate ?? target.ActivatedDate ?? end;
        start = start.AddMinutes(-Math.Max(options.OverlapMinutes, 0));

        var earliest = end.AddHours(-Math.Max(target.LookbackHours, 1));
        if (start < earliest)
            start = earliest;

        if (target.ActivatedDate is { } activated && start < activated)
            start = activated;

        return start > end ? end : start;
    }

    private async Task<OrderSmsSyncState> GetOrAddStateAsync(OrderSmsDispatchTarget target, CancellationToken cancellationToken)
    {
        var state = await stateRepository
            .GetWhere(s => s.SourceCompanyExtensionId == target.SourceCompanyExtensionId)
            .FirstOrDefaultAsync(cancellationToken);
        if (state is not null)
            return state;

        var now = DateTime.UtcNow;
        state = new OrderSmsSyncState
        {
            Id = Guid.NewGuid(),
            CompanyId = target.CompanyId,
            SourceCompanyExtensionId = target.SourceCompanyExtensionId,
            CreatedDate = now,
            UpdatedDate = now,
        };
        await stateRepository.AddAsync(state);
        await stateRepository.SaveChangesAsync();
        return state;
    }

    private async Task MarkStateAsync(OrderSmsSyncState state, byte status, string? message, DateTime? syncedDate, int orderCount)
    {
        var now = DateTime.UtcNow;
        state.LastRunDate = now;
        state.LastRunStatus = status;
        state.LastErrorMessage = Truncate(message, 1000);
        state.LastOrderCount = orderCount;
        if (syncedDate.HasValue)
            state.LastSyncedDate = syncedDate;
        state.UpdatedDate = now;
        await stateRepository.SaveChangesAsync();
    }

    private static string? Truncate(string? value, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;

        var trimmed = value.Trim();
        return trimmed.Length <= maxLength ? trimmed : trimmed[..maxLength];
    }

    /// <summary>
    /// Bir turun okunmuş tanımları. <see cref="Statuses"/>: sitenin durum kodu → durum; <see cref="Templates"/>: durum
    /// kodu → şirketin açık metni; <see cref="Channels"/>: sitenin bilinen sipariş kaynakları; <see cref="ChannelSettings"/>:
    /// şirketin kaynak kararları.
    /// </summary>
    private sealed record RunContext(
        OrderSmsDispatchTarget Target,
        OrderSmsDispatchOptions Options,
        Dictionary<string, OrderSmsProviderStatus> Statuses,
        Dictionary<string, string> Templates,
        Dictionary<string, OrderSmsProviderChannel> Channels,
        Dictionary<string, OrderSmsChannelSetting> ChannelSettings,
        Dictionary<string, OrderSmsCargoMapping> CargoMappings,
        Dictionary<Guid, string> CargoNames,
        string? BrandName,
        DateTime Now);

    private sealed class RunCounter
    {
        public int OrderCount { get; set; }
        public int SentCount { get; set; }
        public int FailedCount { get; set; }
        public int SkippedCount { get; set; }
        public int WaitingCount { get; set; }
        public int RetriedCount { get; set; }
        public int HeldCount { get; set; }

        public void Add(OrderOutcomeKind kind)
        {
            switch (kind)
            {
                case OrderOutcomeKind.Sent: SentCount++; break;
                case OrderOutcomeKind.Failed: FailedCount++; break;
                case OrderOutcomeKind.Waiting: WaitingCount++; break;
                case OrderOutcomeKind.Held: HeldCount++; break;
                default: SkippedCount++; break;
            }
        }

        public OrderSmsRunResult ToResult(Guid companyId, string? errorMessage)
            => new(companyId, OrderCount, SentCount, FailedCount, SkippedCount, WaitingCount, RetriedCount, errorMessage, HeldCount);
    }

    /// <summary>Siparişin değerlendirme sonucu: SMS kaydı açıldı (gönderildi / başarısız / takip ya da sessiz saat bekliyor) ya da neden açılmadı.</summary>
    private enum OrderOutcomeKind
    {
        Sent,
        Failed,
        Waiting,
        Held,
        ChannelClosed,
        NoTemplate,
        TooOld,
        Duplicate,
    }

    /// <param name="ChannelName">Yalnız <see cref="OrderOutcomeKind.ChannelClosed"/>: SMS'i kapalı sipariş kaynağı.</param>
    private sealed record OrderOutcome(OrderOutcomeKind Kind, Guid? MessageId = null, string? ChannelName = null);

    /// <summary>Bildirimin kayda yazılacak sonucu (<see cref="OrderSmsCodes.WebhookEventStatuses"/>).</summary>
    private sealed record WebhookResult(byte StatusCode, string Message, Guid? MessageId)
    {
        public static WebhookResult Processed(string message, Guid? messageId) => new(OrderSmsCodes.WebhookEventStatuses.Processed, message, messageId);
        public static WebhookResult Skipped(string message) => new(OrderSmsCodes.WebhookEventStatuses.Skipped, message, null);
        public static WebhookResult Failed(string message) => new(OrderSmsCodes.WebhookEventStatuses.Failed, message, null);
    }

    #endregion
}
