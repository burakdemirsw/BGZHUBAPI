using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Billing;
using Application.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using OrderTracking.Application.DTOs;
using OrderTracking.Application.Services;
using Storefront.Application.Repositories;
using Storefront.Application.Services;
using Storefront.Domain.Constants;
using Storefront.Domain.Entities;
using Storefront.Persistance.Concretes.Services.Common;
using Storefront.Persistance.Context.Configurations;
using MatchTypes = Storefront.Domain.Constants.StorefrontAttributionCodes.MatchTypes;
using OrderStatuses = Storefront.Domain.Constants.StorefrontAttributionCodes.OrderStatuses;

namespace Storefront.Persistance.Concretes.Services.Attribution;

/// <inheritdoc />
/// <remarks>
/// Kesin eşleşme (tarayıcının bildirdiği ya da ürünü de tutan) değişmez, yalnız tutarı, durumu ve tarihi güncellenir. Olası
/// eşleşme her bakışta yeniden kurulur; siparişten önce yazılmış sohbeti yoksa kaydı silinir. Alınan ürünün sohbetin sepetine
/// eklenmiş olduğu bir kez görülünce kayıtta kalır (direkt katkı).
/// </remarks>
public sealed class StorefrontOrderMatchService(
    IStorefrontRepository<StorefrontOrderCheck> checkRepository,
    IStorefrontRepository<StorefrontAttributedOrder> attributedRepository,
    IStorefrontRepository<StorefrontOrder> orderRepository,
    IStorefrontReferenceRepository referenceRepository,
    StorefrontOrderTouchFinder touchFinder,
    IOrderTrackingOrderReader orderReader,
    ISubscriptionServiceGate subscriptionGate,
    ILogger<StorefrontOrderMatchService> logger) : IStorefrontOrderMatchService
{
    /// <summary>Bir çalışmada siteden okunacak sipariş sayısı: geçmiş doldurulurken sitenin istek sınırına takılmasın.</summary>
    private const int MaxPerRun = 30;
    /// <summary>Lisansı duran şirketin siparişleri bu kadar bekler, sonra sıradan çıkar.</summary>
    private static readonly TimeSpan MaxWait = TimeSpan.FromDays(7);
    /// <summary>Okunamayan ya da ödemesi tamamlanmamış siparişe yeniden bakma aralıkları; bitince sıradan çıkar.</summary>
    private static readonly TimeSpan[] RetryDelays =
    [
        TimeSpan.FromMinutes(5), TimeSpan.FromMinutes(30), TimeSpan.FromHours(2),
        TimeSpan.FromHours(6), TimeSpan.FromHours(12), TimeSpan.FromHours(24),
    ];

    /// <inheritdoc />
    public async Task<IReadOnlyList<Guid>> GetDueAsync(CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        var expired = now - MaxWait;
        await checkRepository.GetWhere(c => c.CreatedDate < expired, tracking: false).ExecuteDeleteAsync(cancellationToken);

        var stopped = (await subscriptionGate.GetStoppedCompanyIdsAsync(AppCodes.StorefrontAssistant, cancellationToken)).ToList();
        return await checkRepository
            .GetWhere(c => c.NextCheckDate <= now && !stopped.Contains(c.CompanyId), tracking: false)
            .OrderBy(c => c.NextCheckDate)
            .Select(c => c.Id)
            .Take(MaxPerRun)
            .ToListAsync(cancellationToken);
    }

    /// <inheritdoc />
    public async Task<bool> CheckAsync(Guid checkId, CancellationToken cancellationToken = default)
    {
        var check = await checkRepository.GetWhere(c => c.Id == checkId, tracking: false).FirstOrDefaultAsync(cancellationToken);
        if (check is null)
            return false;

        try
        {
            return await MatchAsync(check, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            await DeferAsync(check, ex.Message, cancellationToken);
            return false;
        }
    }

    private async Task<bool> MatchAsync(StorefrontOrderCheck check, CancellationToken cancellationToken)
    {
        if (await orderRepository.IsChatOrderAsync(check.CompanyId, check.OrderNumber, check.ExternalOrderId, cancellationToken))
            return await CompleteAsync(check, cancellationToken);

        var record = await attributedRepository.FindOrderAsync(check.CompanyId, check.OrderNumber, check.ExternalOrderId, cancellationToken);
        if (record is null && !await touchFinder.HasIdentifiedSessionAsync(check.CompanyId, check.CompanyExtensionId, check.CreatedDate, cancellationToken))
            return await CompleteAsync(check, cancellationToken);

        if (await referenceRepository.GetEnabledExtensionAsync(check.CompanyExtensionId, cancellationToken) is not { } extension)
        {
            await DeferAsync(check, "Sitenin eklentisi kapalı.", cancellationToken);
            return false;
        }
        if (!OrderTrackingProviderCodes.IsReadable(extension.Code))
            return await CompleteAsync(check, cancellationToken);

        var order = await orderReader.ReadAsync(check.CompanyId, extension.Id, check.OrderNumber, cancellationToken);
        if (order.IsMarketplace)
            return await CompleteAsync(check, cancellationToken);

        var orderDate = ToUtc(order.OrderDate) ?? check.CreatedDate;
        var status = StatusCodeOf(extension.Code, order);
        var contact = new StorefrontOrderContact(
            check.CompanyId,
            check.CompanyExtensionId,
            orderDate,
            StorefrontContactRules.TryNormalizeMobile(order.DeliveryAddress?.Phone),
            check.ExternalMemberId,
            order.Items.Select(i => i.ExternalProductId).OfType<string>().ToHashSet(StringComparer.Ordinal));
        if (record is null || !MatchTypes.Certain.Contains(record.MatchType))
        {
            var touch = await touchFinder.FindAsync(contact, cancellationToken);
            if (touch is null)
            {
                if (record is not null)
                {
                    attributedRepository.Remove(record);
                    await attributedRepository.SaveChangesAsync();
                }
                return await CompleteAsync(check, cancellationToken);
            }

            // Ödemesi tamamlanmamış yeni sipariş kaydedilmez; tamamlanınca bakılır.
            if (record is null && status == OrderStatuses.PreOrder)
            {
                await DeferAsync(check, "Siparişin ödemesi tamamlanmadı.", cancellationToken);
                return false;
            }

            record ??= await AddRecordAsync(check);
            record.WidgetId = touch.WidgetId;
            record.SessionId = touch.SessionId;
            record.MatchType = touch.MatchType;
            record.TouchDate = touch.TouchDate;
            record.HasCartProduct = touch.HasCartProduct;
        }
        else if (!record.HasCartProduct)
        {
            record.HasCartProduct = await touchFinder.HasCartProductAsync(record.SessionId, contact, cancellationToken);
        }

        record.ExternalOrderId ??= check.ExternalOrderId;
        record.ExternalStatusCode = status;
        record.CreatedDate = orderDate;
        record.UpdatedDate = DateTime.UtcNow;
        var amount = (decimal)order.TotalAmount;
        if (amount is >= 0 and <= StorefrontAttributionQueries.MaxAmount)
        {
            record.Amount = Math.Round(amount, 2);
            record.CurrencyCode = null;
            record.IsAmountConfirmed = true;
        }
        await attributedRepository.SaveChangesAsync();

        if (status == OrderStatuses.PreOrder)
        {
            await DeferAsync(check, "Siparişin ödemesi tamamlanmadı.", cancellationToken);
            return true;
        }
        await CompleteAsync(check, cancellationToken);
        return true;
    }

    private async Task<StorefrontAttributedOrder> AddRecordAsync(StorefrontOrderCheck check)
    {
        var record = new StorefrontAttributedOrder
        {
            Id = Guid.NewGuid(),
            CompanyId = check.CompanyId,
            OrderNumber = check.OrderNumber,
            ExternalOrderId = check.ExternalOrderId,
        };
        await attributedRepository.AddAsync(record);
        return record;
    }

    /// <summary>
    /// Siparişi sıradan çıkarır (dönen değer hep false: yeni bir bağlantı kurulmadı). Bakılırken yeni bir bildirim geldiyse satır
    /// kalır; sipariş yeniden okunur.
    /// </summary>
    private async Task<bool> CompleteAsync(StorefrontOrderCheck check, CancellationToken cancellationToken)
    {
        await checkRepository
            .GetWhere(c => c.Id == check.Id && c.UpdatedDate == check.UpdatedDate, tracking: false)
            .ExecuteDeleteAsync(cancellationToken);
        return false;
    }

    /// <summary>Siparişe sonra yeniden bakılır; denemeler bittiyse sıradan çıkar.</summary>
    private async Task DeferAsync(StorefrontOrderCheck check, string reason, CancellationToken cancellationToken)
    {
        if (check.TryCount >= RetryDelays.Length)
        {
            logger.LogInformation("Sipariş sohbetlerle karşılaştırılamadı, sıradan çıkarıldı: CompanyId={CompanyId}, Neden={Reason}", check.CompanyId, reason);
            await CompleteAsync(check, cancellationToken);
            return;
        }

        var now = DateTime.UtcNow;
        var nextCheck = now + RetryDelays[check.TryCount];
        var message = reason.Length > StorefrontOrderCheckConfiguration.MaxErrorMessageLength
            ? reason[..StorefrontOrderCheckConfiguration.MaxErrorMessageLength]
            : reason;
        await checkRepository
            .GetWhere(c => c.Id == check.Id, tracking: false)
            .ExecuteUpdateAsync(s => s
                .SetProperty(c => c.TryCount, c => c.TryCount + 1)
                .SetProperty(c => c.NextCheckDate, nextCheck)
                .SetProperty(c => c.ErrorMessage, message)
                .SetProperty(c => c.UpdatedDate, now), cancellationToken);
    }

    /// <summary>
    /// Siparişin durumu <see cref="OrderStatuses"/> ölçeğinde. Ticimax'te ödenmiş sipariş de mağaza onaylayana kadar "ön sipariş"
    /// kalabilir; onaylı ödemesi olan sipariş satıştır.
    /// </summary>
    private static int StatusCodeOf(string extensionCode, OrderTrackingProviderOrder order)
    {
        if (OrderTrackingProviderCodes.Normalize(extensionCode) == OrderTrackingProviderCodes.Ticimax)
            return order is { StatusCode: OrderStatuses.PreOrder, IsPaymentApproved: true } ? OrderStatuses.AwaitingApproval : order.StatusCode;
        if (order.StatusKey is { } key)
            return IkasStorefrontAttributionWebhookHandler.StatusCodes.GetValueOrDefault(key, OrderStatuses.Approved);
        return order.State switch
        {
            OrderTrackingOrderState.Cancelled => OrderStatuses.Cancelled,
            OrderTrackingOrderState.Refunded => OrderStatuses.Refunded,
            _ => OrderStatuses.Approved,
        };
    }

    /// <summary>Ticimax sipariş tarihini Türkiye saatiyle (saat dilimi belirtmeden), ikas ve Shopify UTC verir.</summary>
    private static DateTime? ToUtc(DateTime? orderDate)
        => orderDate switch
        {
            null => null,
            { Kind: DateTimeKind.Unspecified } local => StorefrontPanelPeriod.TurkeyToUtc(local),
            { } date => date.ToUniversalTime(),
        };
}
