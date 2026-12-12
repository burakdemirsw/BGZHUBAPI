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
/// Tek şirketin gönderim turu (kendi DI kapsamında çalışır): e-ticaret sitesinden durumu değişen siparişleri okur,
/// siparişin durumu için şirketin o sitede açtığı metni (dbo.OrderSmsTemplates) doldurur ve SMS terminaliyle gönderir.
/// Aynı sipariş + durum için kayıt bir kez açılır ve SMS'ten önce yazılır; böylece sonuç yazılamasa bile ikinci bir SMS
/// gitmez. Ardından başarısız kayıtları yeniden dener, takip numarası bekleyenlere bakar.
/// </summary>
public sealed class OrderSmsCompanyDispatcher(
    IEnumerable<IOrderSmsOrderSource> sources,
    IOrderSmsRepository<OrderSmsProviderStatus> statusRepository,
    IOrderSmsRepository<OrderSmsTemplate> templateRepository,
    IOrderSmsRepository<OrderSmsCargoMapping> cargoMappingRepository,
    IOrderSmsRepository<OrderSmsSyncState> stateRepository,
    IOrderSmsRepository<OrderSmsMessage> messageRepository,
    IOrderSmsReferenceRepository referenceRepository,
    ISmsSenderService smsSender,
    ILogger<OrderSmsCompanyDispatcher> logger)
{
    /// <summary>Bir turda yeniden denenecek en fazla başarısız kayıt.</summary>
    private const int MaxRetriesPerRun = 50;

    /// <summary>Bir turda siteden yeniden okunacak en fazla "takip numarası bekleniyor" kaydı.</summary>
    private const int MaxTrackingChecksPerRun = 20;

    /// <summary>Kargo eşlemesinin "son görülme" zamanı her siparişte değil, en çok bu aralıkla yazılır.</summary>
    private static readonly TimeSpan CargoSeenRefreshInterval = TimeSpan.FromHours(1);

    /// <summary>
    /// Durumu değişen siparişleri tarar. Site okunamazsa tarama penceresi ilerlemez (sonraki turda aynı aralık okunur);
    /// yeniden denemeler yine yapılır.
    /// </summary>
    public async Task<OrderSmsRunResult> RunAsync(OrderSmsDispatchTarget target, OrderSmsDispatchOptions options, CancellationToken cancellationToken)
    {
        var counter = new RunCounter();
        var source = FindSource(target.SourceProviderCode);
        if (source is null)
            return counter.ToResult(target.CompanyId, OrderSmsErrors.SourceNotSupported(target.SourceProviderCode).Message);

        var context = await LoadContextAsync(target, options, cancellationToken);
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
            await MarkStateAsync(state, OrderSmsCodes.SyncStatuses.Failed, ex.Message, null, 0);
            await RetryPendingAsync(context, source, counter, cancellationToken);
            return counter.ToResult(target.CompanyId, ex.Message);
        }

        counter.OrderCount = orders.Count;
        foreach (var order in orders)
        {
            cancellationToken.ThrowIfCancellationRequested();
            await ProcessSafeAsync(context, order, applyAgeLimit: true, counter, cancellationToken);
        }

        // Ticimax siparişleri durum tarihine göre değil ID'ye göre sıralar; sınıra takılan tur eksik kalmış olabilir.
        var warning = orders.Count >= options.MaxOrdersPerRun
            ? $"Bir turda en fazla {options.MaxOrdersPerRun} sipariş okunur; bu turda bazı siparişler atlanmış olabilir."
            : null;
        await MarkStateAsync(state, OrderSmsCodes.SyncStatuses.Succeeded, warning, end, orders.Count);

        await RetryPendingAsync(context, source, counter, cancellationToken);
        return counter.ToResult(target.CompanyId, null);
    }

    /// <summary>
    /// Tek siparişi şimdiki durumuyla değerlendirir (panelden deneme). Sipariş yaşı sınırı uygulanmaz; aynı durumun SMS'i
    /// daha önce açıldıysa yine gönderilmez.
    /// </summary>
    public async Task<OrderSmsRunResult> RunSingleAsync(
        OrderSmsDispatchTarget target,
        OrderSmsDispatchOptions options,
        string orderNumber,
        CancellationToken cancellationToken)
    {
        var source = FindSource(target.SourceProviderCode)
                     ?? throw OrderSmsErrors.SourceNotSupported(target.SourceProviderCode);
        var order = await source.GetOrderAsync(target.CompanyId, orderNumber, cancellationToken)
                    ?? throw OrderSmsErrors.OrderNotFound(orderNumber);

        var context = await LoadContextAsync(target, options, cancellationToken);
        var counter = new RunCounter { OrderCount = 1 };
        await ProcessSafeAsync(context, order, applyAgeLimit: false, counter, cancellationToken);
        return counter.ToResult(target.CompanyId, null);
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
            result = await smsSender.SendSmsAsync(message.CompanyId, message.PhoneNumber!, message.Message!, smsProviderCode, cancellationToken);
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

    #region Sipariş

    private async Task ProcessSafeAsync(RunContext context, OrderSmsSourceOrder order, bool applyAgeLimit, RunCounter counter, CancellationToken cancellationToken)
    {
        try
        {
            await ProcessAsync(context, order, applyAgeLimit, counter, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Tek siparişin hatası turu kesmez.
            counter.FailedCount++;
            logger.LogError(ex, "E-Ticaret SMS: sipariş işlenemedi. CompanyId={CompanyId}, OrderNumber={OrderNumber}",
                context.Target.CompanyId, order.OrderNumber);
        }
    }

    private async Task ProcessAsync(RunContext context, OrderSmsSourceOrder order, bool applyAgeLimit, RunCounter counter, CancellationToken cancellationToken)
    {
        await TouchCargoMappingAsync(context, order);

        var statusCode = order.ProviderStatusCode?.Trim() ?? string.Empty;
        if (!context.Statuses.TryGetValue(statusCode, out var status)
            || !context.Templates.TryGetValue(statusCode, out var template))
        {
            counter.SkippedCount++;
            return;
        }

        statusCode = status.StatusCode;
        if (applyAgeLimit && status.MaxOrderAgeHours is { } maxAge && order.OrderDate is { } orderDate
            && orderDate < context.Now.AddHours(-maxAge))
        {
            counter.SkippedCount++;
            return;
        }

        var sourceId = context.Target.SourceCompanyExtensionId;
        var orderNumber = Truncate(order.OrderNumber, 100)!;
        var exists = await messageRepository
            .GetWhere(m => m.SourceCompanyExtensionId == sourceId && m.OrderNumber == orderNumber && m.ProviderStatusCode == statusCode, tracking: false)
            .AnyAsync(cancellationToken);
        if (exists)
        {
            counter.SkippedCount++;
            return;
        }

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
            if (await TryInsertAsync(message, cancellationToken)) counter.WaitingCount++;
            else counter.SkippedCount++;
            return;
        }

        message.Message = Render(context, template, order, message.ProviderStatusName);

        if (message.PhoneNumber is null)
        {
            MarkPhoneMissing(message);
            if (await TryInsertAsync(message, cancellationToken)) counter.FailedCount++;
            else counter.SkippedCount++;
            return;
        }

        message.StatusCode = Statuses.Sending;
        if (!await TryInsertAsync(message, cancellationToken))
        {
            counter.SkippedCount++;
            return;
        }

        await SendAsync(message, context.Target.SmsProviderCode, cancellationToken);
        if (message.StatusCode == Statuses.Sent) counter.SentCount++;
        else counter.FailedCount++;
    }

    /// <summary>
    /// Kaydı açar. Aynı sipariş + durum için başka bir tur (ör. elle tarama ile arka plan işi aynı anda) kaydı önce açtıysa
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
    /// deneme hakkı biten kayıt; metni kapatılmış durum ve pencereden (MaxWindowHours) eski kayıt yeniden denenmez.
    /// </summary>
    private async Task RetryFailedAsync(RunContext context, RunCounter counter, CancellationToken cancellationToken)
    {
        var options = context.Options;
        var sourceId = context.Target.SourceCompanyExtensionId;
        var retryBefore = context.Now.AddMinutes(-Math.Max(options.RetryDelayMinutes, 1));
        var oldest = context.Now.AddHours(-Math.Max(options.MaxWindowHours, 1));
        var maxTry = Math.Max(options.MaxTryCount, 1);

        var failed = await messageRepository
            .GetWhere(m => m.SourceCompanyExtensionId == sourceId
                           && m.StatusCode == Statuses.Failed
                           && m.TryCount < maxTry
                           && m.ErrorCode != OrderSmsCodes.ErrorCodes.PhoneMissing
                           && m.ErrorCode != OrderSmsCodes.ErrorCodes.TrackingTimeout
                           && m.ErrorCode != OrderSmsCodes.ErrorCodes.TemplateDisabled
                           && m.Message != null
                           && m.PhoneNumber != null
                           && m.LastTryDate <= retryBefore
                           && m.CreatedDate >= oldest)
            .OrderBy(m => m.LastTryDate)
            .Take(MaxRetriesPerRun)
            .ToListAsync(cancellationToken);

        foreach (var message in failed)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!context.Templates.ContainsKey(message.ProviderStatusCode))
                continue;

            await SendAsync(message, context.Target.SmsProviderCode, cancellationToken);
            counter.RetriedCount++;
            if (message.StatusCode == Statuses.Sent) counter.SentCount++;
            else counter.FailedCount++;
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

            if (!context.Templates.TryGetValue(message.ProviderStatusCode, out var template))
            {
                Fail(message, OrderSmsCodes.ErrorCodes.TemplateDisabled, "Bu sipariş durumunun SMS metni kapatıldı; SMS gönderilmedi.");
                await messageRepository.SaveChangesAsync();
                continue;
            }

            OrderSmsSourceOrder? order;
            try
            {
                order = await source.GetOrderAsync(context.Target.CompanyId, message.OrderNumber, cancellationToken);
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

            await SendAsync(message, context.Target.SmsProviderCode, cancellationToken);
            counter.RetriedCount++;
            if (message.StatusCode == Statuses.Sent) counter.SentCount++;
            else counter.FailedCount++;
        }
    }

    private static void Fail(OrderSmsMessage message, string errorCode, string errorMessage)
    {
        message.StatusCode = Statuses.Failed;
        message.ErrorCode = errorCode;
        message.ErrorMessage = errorMessage;
        message.UpdatedDate = DateTime.UtcNow;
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
            var isStale = mapping.LastSeenDate is null || mapping.LastSeenDate < now - CargoSeenRefreshInterval;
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
            cargoMappings,
            await referenceRepository.GetExtensionNamesAsync(cargoIds, cancellationToken),
            await referenceRepository.GetCompanyNameAsync(target.CompanyId, cancellationToken),
            DateTime.UtcNow);
    }

    /// <summary>
    /// Pencere başı: son başarılı taramanın sonu (yoksa modülün açıldığı an), örtüşme payı kadar geri. Modülün açıldığı
    /// andan ve MaxWindowHours'tan daha geriye gidilmez; böylece açılmadan önceki ya da uzun kesintideki durum
    /// değişikliklerine toplu SMS gitmez.
    /// </summary>
    private static DateTime ResolveWindowStart(OrderSmsSyncState state, OrderSmsDispatchTarget target, OrderSmsDispatchOptions options, DateTime end)
    {
        var start = state.LastSyncedDate ?? target.ActivatedDate ?? end;
        start = start.AddMinutes(-Math.Max(options.OverlapMinutes, 0));

        var earliest = end.AddHours(-Math.Max(options.MaxWindowHours, 1));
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
    /// kodu → şirketin açık metni.
    /// </summary>
    private sealed record RunContext(
        OrderSmsDispatchTarget Target,
        OrderSmsDispatchOptions Options,
        Dictionary<string, OrderSmsProviderStatus> Statuses,
        Dictionary<string, string> Templates,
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

        public OrderSmsRunResult ToResult(Guid companyId, string? errorMessage)
            => new(companyId, OrderCount, SentCount, FailedCount, SkippedCount, WaitingCount, RetriedCount, errorMessage);
    }

    #endregion
}
