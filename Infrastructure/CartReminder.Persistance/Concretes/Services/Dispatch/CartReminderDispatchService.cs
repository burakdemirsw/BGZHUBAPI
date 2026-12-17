using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Billing;
using Application.Services;
using CartReminder.Application.DTOs;
using CartReminder.Application.Repositories;
using CartReminder.Application.Services;
using CartReminder.Domain.Constants;
using CartReminder.Domain.Entities;
using CartReminder.Domain.Exceptions;
using CartReminder.Persistance.Concretes.Services.Common;
using Domain.Exceptions;
using Extension.Application.Services.Sms;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace CartReminder.Persistance.Concretes.Services.Dispatch;

/// <inheritdoc />
public sealed class CartReminderDispatchService(
    ICartReminderReferenceRepository referenceRepository,
    ICartReminderRepository<CartReminderMessage> messageRepository,
    ICartReminderRepository<CartReminderSetting> settingRepository,
    ICartReminderRepository<CartReminderVoucherSetting> voucherRepository,
    CartReminderSourceResolver sourceResolver,
    CartReminderSendRunner sendRunner,
    ISmsSenderService smsSender,
    ISubscriptionServiceGate serviceGate,
    IServiceScopeFactory scopeFactory,
    ILogger<CartReminderDispatchService> logger) : ICartReminderDispatchService
{
    /// <summary>Panelde gösterilen ödemesiz siparişlerin dönemi (saat).</summary>
    private const int UnpaidOrdersHours = 24;

    /// <inheritdoc />
    public async Task<int> RunAsync(CartReminderJobOptions options, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(options);
        var targets = await referenceRepository.GetTargetsAsync(null, cancellationToken);
        if (targets.Count == 0)
            return 0;

        var stoppedCompanyIds = await serviceGate.GetStoppedCompanyIdsAsync(AppCodes.CartReminder, cancellationToken);
        var sentCount = 0;
        foreach (var target in targets.Where(t => !stoppedCompanyIds.Contains(t.CompanyId)))
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                // Her şirket kendi kapsamında çalışır: izlenen kayıtlar ve hata durumu birbirine karışmaz.
                await using var scope = scopeFactory.CreateAsyncScope();
                sentCount += await scope.ServiceProvider.GetRequiredService<CartReminderCompanyRunner>().RunAsync(target, options, cancellationToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "Sepet Hatırlatma turu başarısız. CompanyId={CompanyId}", target.CompanyId);
            }
        }

        return sentCount;
    }

    /// <inheritdoc />
    public async Task<List<CartReminderUnpaidOrderResponse>> GetUnpaidOrdersAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var companyId = await referenceRepository.ResolveCompanyIdAsync(userId, cancellationToken);
        var site = await sourceResolver.GetSelectedSiteAsync(companyId, cancellationToken);
        var now = DateTime.UtcNow;
        var orders = await sourceResolver.GetSource(site.Code).GetUnpaidOrdersAsync(companyId, now.AddHours(-UnpaidOrdersHours), now, cancellationToken);

        var orderNumbers = orders.Select(o => o.OrderNumber).ToList();
        var statuses = (await messageRepository
                .GetWhere(m => m.SourceCompanyExtensionId == site.CompanyExtensionId && orderNumbers.Contains(m.OrderNumber), tracking: false)
                .Select(m => new { m.OrderNumber, m.StatusCode })
                .ToListAsync(cancellationToken))
            .ToDictionary(m => m.OrderNumber, m => m.StatusCode, StringComparer.OrdinalIgnoreCase);

        return orders
            .Select(o => new CartReminderUnpaidOrderResponse(
                o.OrderNumber,
                o.DisplayNumber,
                o.OrderDateUtc,
                o.StatusName,
                o.CustomerName,
                CartReminderPhoneNumber.Mask(CartReminderPhoneNumber.Normalize(o.PhoneNumber)),
                o.OrderAmount,
                o.CurrencyCode,
                statuses.TryGetValue(o.OrderNumber, out var status) ? status : null))
            .ToList();
    }

    /// <inheritdoc />
    public async Task<CartReminderMessageResponse> SendOrderAsync(Guid userId, string orderNumber, CancellationToken cancellationToken = default)
    {
        var number = CartReminderText.TrimToNull(orderNumber) ?? throw CartReminderErrors.OrderNumberRequired;
        var (companyId, target) = await ResolveTargetAsync(userId, cancellationToken);
        var source = sourceResolver.GetSource(target.SourceProviderCode);

        // Liste anahtarı (Reference), panelde yazılan ise görünen numarayı gönderir.
        var message = await FindMessageAsync(target, number, number, cancellationToken);
        if (message is null)
        {
            // Numarası olmayan sitede (ikas) yalnız listedeki anahtar bulunur; yazılan numara aranmaz.
            var order = await source.GetOrderAsync(companyId, number, cancellationToken)
                        ?? throw CartReminderErrors.OrderNotFound(source.CanSendByNumber ? number : null);

            message = await FindMessageAsync(target, order.OrderNumber, order.DisplayNumber, cancellationToken);
            if (message is null)
            {
                // Ödemesi olan sipariş için kayıt açılmaz; listede gereksiz "gönderilmedi" satırı birikmesin.
                if (CartReminderReasonTexts.ReasonOf(order.PaymentState) is { } reason)
                    throw CartReminderErrors.OrderNotUnpaid(CartReminderReasonTexts.Of(reason));

                var now = DateTime.UtcNow;
                message = CartReminderMessageFactory.Create(target, order, now, now, isManual: true);
                await messageRepository.AddAsync(message);
                await messageRepository.SaveChangesAsync();
            }
        }

        return await SendAsync(message, target, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<CartReminderMessageResponse> SendMessageAsync(Guid userId, Guid messageId, CancellationToken cancellationToken = default)
    {
        var (companyId, target) = await ResolveTargetAsync(userId, cancellationToken);
        var message = await messageRepository
            .GetWhere(m => m.Id == messageId && m.CompanyId == companyId, tracking: false)
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw CartReminderErrors.MessageNotFound;

        // Site değiştiyse sipariş yeni sitede aranmaz: aynı numaralı başka bir sipariş olabilir.
        if (message.SourceCompanyExtensionId != target.SourceCompanyExtensionId)
            throw CartReminderErrors.MessageNotSendable;

        return await SendAsync(message, target, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<CartReminderTestResponse> SendTestAsync(Guid userId, SendCartReminderTestRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var companyId = await referenceRepository.ResolveCompanyIdAsync(userId, cancellationToken);
        await EnsureNotStoppedAsync(companyId, cancellationToken);
        var phone = CartReminderPhoneNumber.Normalize(request.PhoneNumber) ?? throw CartReminderErrors.PhoneInvalid;
        var smsProviderCode = await sourceResolver.GetSelectedSmsProviderAsync(companyId, cancellationToken);

        var setting = await settingRepository.GetWhere(s => s.CompanyId == companyId, tracking: false).FirstAsync(cancellationToken);
        var voucher = request.IsVoucher
            ? CartReminderVoucherMapper.ToResponse(
                await voucherRepository.GetWhere(v => v.CompanyId == companyId, tracking: false).FirstOrDefaultAsync(cancellationToken))
            : null;
        var brandName = await referenceRepository.GetCompanyNameAsync(companyId, cancellationToken);
        var storeUrl = setting.StoreUrl ?? await FindSiteUrlAsync(companyId, cancellationToken);
        var text = CartReminderMessageRenderer.Render(
            voucher is null ? setting.Template : setting.VoucherTemplate,
            CartReminderMessageRenderer.SampleValues(brandName, storeUrl, voucher));

        var result = await smsSender.SendSmsAsync(companyId, AppCodes.CartReminder, phone, text, smsProviderCode, cancellationToken);
        return new CartReminderTestResponse(
            result.IsSuccess,
            text,
            result.IsSuccess ? null : result.ErrorMessage ?? result.ErrorCode ?? "SMS gönderilemedi.");
    }

    private async Task<CartReminderMessageResponse> SendAsync(CartReminderMessage message, CartReminderTarget target, CancellationToken cancellationToken)
    {
        if (message.StatusCode == CartReminderCodes.MessageStatuses.Sending)
            throw CartReminderErrors.SendInProgress;
        if (CartReminderMessageMapper.IsSent(message))
            throw CartReminderErrors.MessageAlreadySent;
        if (!CartReminderMessageMapper.CanSend(message))
            throw CartReminderErrors.OrderNotUnpaid(message.ReasonMessage ?? string.Empty);

        // Zamanlanmış tur aynı kaydı o anda aldıysa ikinci SMS gitmez.
        var sent = await sendRunner.SendAsync(message.Id, target, isManual: true, cancellationToken)
                   ?? throw CartReminderErrors.SendInProgress;
        return CartReminderMessageMapper.ToResponse(sent);
    }

    /// <summary>Sitedeki kaydın hatırlatması: anahtarıyla ya da panelde görünen numarasıyla.</summary>
    private Task<CartReminderMessage?> FindMessageAsync(CartReminderTarget target, string key, string? displayNumber, CancellationToken cancellationToken)
        => messageRepository
            .GetWhere(m => m.SourceCompanyExtensionId == target.SourceCompanyExtensionId
                           && (m.OrderNumber == key || (displayNumber != null && m.DisplayNumber == displayNumber)), tracking: false)
            .FirstOrDefaultAsync(cancellationToken);

    private async Task<(Guid CompanyId, CartReminderTarget Target)> ResolveTargetAsync(Guid userId, CancellationToken cancellationToken)
    {
        var companyId = await referenceRepository.ResolveCompanyIdAsync(userId, cancellationToken);
        await EnsureNotStoppedAsync(companyId, cancellationToken);
        var target = (await referenceRepository.GetTargetsAsync(companyId, cancellationToken)).FirstOrDefault()
                     ?? throw CartReminderErrors.TargetUnavailable;
        return (companyId, target);
    }

    /// <summary>Lisansı biten şirkette kayıt açılmadan durulur.</summary>
    private async Task EnsureNotStoppedAsync(Guid companyId, CancellationToken cancellationToken)
    {
        if (await serviceGate.IsStoppedAsync(companyId, AppCodes.CartReminder, cancellationToken))
            throw AppErrors.SubscriptionEnded;
    }

    /// <summary>Deneme SMS'i site seçilmeden ya da site kapalıyken de gönderilebilir; adres o zaman boş kalır.</summary>
    private async Task<string?> FindSiteUrlAsync(Guid companyId, CancellationToken cancellationToken)
    {
        try
        {
            var site = await sourceResolver.GetSelectedSiteAsync(companyId, cancellationToken);
            return await sourceResolver.GetSource(site.Code).GetSiteUrlAsync(companyId, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return null;
        }
    }
}
