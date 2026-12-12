using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.BackgroundJobs;
using Application.Services.BackgroundJobs;
using Extension.Application.DTOs.Sms;
using Extension.Application.Services.Sms;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using OrderSms.Application.DTOs;
using OrderSms.Application.Repositories;
using OrderSms.Application.Services;
using OrderSms.Domain.Constants;
using OrderSms.Domain.Entities;
using OrderSms.Domain.Exceptions;
using OrderSms.Persistance.Concretes.Services.Common;

namespace OrderSms.Persistance.Concretes.Services.Dispatch;

/// <inheritdoc />
public sealed class OrderSmsDispatchService(
    IOrderSmsReferenceRepository referenceRepository,
    IOrderSmsRepository<OrderSmsSetting> settingRepository,
    IOrderSmsRepository<OrderSmsMessage> messageRepository,
    IOrderSmsRepository<OrderSmsProviderStatus> statusRepository,
    IOrderSmsRepository<OrderSmsTemplate> templateRepository,
    OrderSmsCompanyDispatcher dispatcher,
    IBackgroundJobService backgroundJobService,
    ISmsSenderService smsSender,
    IServiceScopeFactory scopeFactory,
    IOptions<OrderSmsDispatchOptions> options,
    ILogger<OrderSmsDispatchService> logger) : IOrderSmsDispatchService
{
    /// <summary>Sipariş durumu seçilmeden gönderilen deneme SMS'inin metni.</summary>
    private const string TestTemplate = "{BrandName} sipariş bilgilendirme SMS'i denemesidir.";

    /// <inheritdoc />
    public async Task<IReadOnlyList<OrderSmsRunResult>> RunDueAsync(CancellationToken cancellationToken = default)
    {
        var settings = await backgroundJobService.BindSettingsAsync(
            BackgroundJobCodes.OrderSmsDispatch, CopyDefaults(options.Value), cancellationToken);
        var targets = await referenceRepository.GetDispatchTargetsAsync(null, cancellationToken);

        var results = new List<OrderSmsRunResult>();
        foreach (var target in targets)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                // Her şirket kendi kapsamında çalışır: izlenen kayıtlar ve hata durumu birbirine karışmaz.
                await using var scope = scopeFactory.CreateAsyncScope();
                var runner = scope.ServiceProvider.GetRequiredService<OrderSmsCompanyDispatcher>();
                results.Add(await runner.RunAsync(target, settings, cancellationToken));
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "E-Ticaret SMS turu başarısız. CompanyId={CompanyId}", target.CompanyId);
                results.Add(new OrderSmsRunResult(target.CompanyId, 0, 0, 0, 0, 0, 0, ex.Message));
            }
        }

        return results;
    }

    /// <inheritdoc />
    public async Task<OrderSmsRunResult> RunNowAsync(Guid userId, RunOrderSmsRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var companyId = await referenceRepository.ResolveCompanyIdAsync(userId, cancellationToken);
        var target = (await referenceRepository.GetDispatchTargetsAsync(companyId, cancellationToken)).FirstOrDefault()
                     ?? throw OrderSmsErrors.TargetUnavailable;
        var settings = await BindSettingsOrDefaultsAsync(cancellationToken);

        if (!string.IsNullOrWhiteSpace(request.OrderNumber))
            return await dispatcher.RunSingleAsync(target, settings, request.OrderNumber.Trim(), cancellationToken);

        // Kapalı modülde tam tarama yapılmaz: kapalıyken değişen siparişlere toplu SMS gitmesin.
        var isEnabled = await settingRepository
            .GetWhere(s => s.CompanyId == companyId, tracking: false)
            .Select(s => s.IsEnabled)
            .FirstOrDefaultAsync(cancellationToken);
        if (!isEnabled)
            throw OrderSmsErrors.ModuleDisabled;

        return await dispatcher.RunAsync(target, settings, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<OrderSmsMessageResponse> RetryAsync(Guid userId, Guid messageId, CancellationToken cancellationToken = default)
    {
        var companyId = await referenceRepository.ResolveCompanyIdAsync(userId, cancellationToken);
        var message = await messageRepository
            .GetWhere(m => m.Id == messageId && m.CompanyId == companyId)
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw OrderSmsErrors.MessageNotFound;

        if (message.StatusCode == OrderSmsCodes.MessageStatuses.Sent)
            throw OrderSmsErrors.MessageAlreadySent;
        if (!OrderSmsMessageMapper.CanRetry(message))
            throw OrderSmsErrors.MessageNotRetryable;

        var smsProviderCode = await ResolveSmsProviderCodeAsync(companyId, cancellationToken);
        await dispatcher.SendAsync(message, smsProviderCode, cancellationToken);

        return OrderSmsMessageMapper.ToResponse(message);
    }

    /// <inheritdoc />
    public async Task<OrderSmsTestResponse> SendTestAsync(Guid userId, SendOrderSmsTestRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var companyId = await referenceRepository.ResolveCompanyIdAsync(userId, cancellationToken);
        var phone = OrderSmsPhoneNumber.Normalize(request.PhoneNumber) ?? throw OrderSmsErrors.PhoneInvalid;
        var smsProviderCode = await ResolveSmsProviderCodeAsync(companyId, cancellationToken);
        var (template, statusName) = await ResolveTestTemplateAsync(companyId, request.OrderStatusCode, cancellationToken);
        var brandName = await referenceRepository.GetCompanyNameAsync(companyId, cancellationToken);
        var text = OrderSmsMessageRenderer.Render(template, OrderSmsMessageRenderer.SampleValues(brandName, statusName));

        SmsSendResult result;
        try
        {
            result = await smsSender.SendSmsAsync(companyId, phone, text, smsProviderCode, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "E-Ticaret SMS: deneme SMS'i gönderilemedi. CompanyId={CompanyId}", companyId);
            result = new SmsSendResult(false, null, OrderSmsCodes.ErrorCodes.SendException, ex.Message);
        }

        return new OrderSmsTestResponse(
            result.IsSuccess,
            text,
            result.IsSuccess ? null : result.ErrorMessage ?? result.ErrorCode ?? "SMS gönderilemedi.");
    }

    /// <summary>Ayardaki SMS terminalinin kodu; seçilmemiş ya da şirkette kapalıysa hata.</summary>
    private async Task<string> ResolveSmsProviderCodeAsync(Guid companyId, CancellationToken cancellationToken)
    {
        var smsExtensionId = await settingRepository
            .GetWhere(s => s.CompanyId == companyId, tracking: false)
            .Select(s => s.SmsCompanyExtensionId)
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw OrderSmsErrors.SmsExtensionInvalid;

        var extension = await referenceRepository.GetCompanyExtensionAsync(smsExtensionId, cancellationToken);
        if (extension is null || extension.CompanyId != companyId || !extension.IsUsable
            || !string.Equals(extension.CategoryCode, OrderSmsCodes.ExtensionCategories.SmsTerminal, StringComparison.OrdinalIgnoreCase))
            throw OrderSmsErrors.SmsExtensionInvalid;

        return OrderSmsProviderCode.Normalize(extension.Code);
    }

    /// <summary>
    /// Durum verildiyse şirketin seçili sitede o durum için yazdığı metin (yoksa önerilen metin) ve durumun adı; verilmediyse
    /// genel deneme metni.
    /// </summary>
    private async Task<(string Template, string? StatusName)> ResolveTestTemplateAsync(Guid companyId, string? orderStatusCode, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(orderStatusCode))
            return (TestTemplate, null);

        var source = await referenceRepository.GetSelectedSourceAsync(settingRepository, companyId, cancellationToken)
                     ?? throw OrderSmsErrors.SourceNotSelected;

        var code = orderStatusCode.Trim();
        var status = await statusRepository
            .GetWhere(s => s.ProviderCode == source.ProviderCode && s.StatusCode == code && s.IsActive, tracking: false)
            .Select(s => new { s.StatusName, s.DefaultTemplate })
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw OrderSmsErrors.StatusNotFound(code);

        var companyTemplate = await templateRepository
            .GetWhere(t => t.SourceCompanyExtensionId == source.CompanyExtensionId && t.ProviderStatusCode == code, tracking: false)
            .Select(t => t.Template)
            .FirstOrDefaultAsync(cancellationToken);

        return (string.IsNullOrWhiteSpace(companyTemplate) ? status.DefaultTemplate : companyTemplate, status.StatusName);
    }

    /// <summary>
    /// Panelden çağrılan uçlar iş henüz kaydedilmemişken de (uygulama ilk açılışta) çalışabilsin diye iş parametreleri
    /// okunamazsa appsettings varsayılanları kullanılır.
    /// </summary>
    private async Task<OrderSmsDispatchOptions> BindSettingsOrDefaultsAsync(CancellationToken cancellationToken)
    {
        try
        {
            return await backgroundJobService.BindSettingsAsync(
                BackgroundJobCodes.OrderSmsDispatch, CopyDefaults(options.Value), cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "E-Ticaret SMS iş parametreleri okunamadı; varsayılanlar kullanılıyor.");
            return CopyDefaults(options.Value);
        }
    }

    private static OrderSmsDispatchOptions CopyDefaults(OrderSmsDispatchOptions source) => new()
    {
        Enabled = source.Enabled,
        PollSeconds = source.PollSeconds,
        OverlapMinutes = source.OverlapMinutes,
        MaxWindowHours = source.MaxWindowHours,
        MaxOrdersPerRun = source.MaxOrdersPerRun,
        MaxTryCount = source.MaxTryCount,
        RetryDelayMinutes = source.RetryDelayMinutes,
        TrackingWaitHours = source.TrackingWaitHours,
    };
}
