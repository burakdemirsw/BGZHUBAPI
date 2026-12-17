using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CartReminder.Application.DTOs;
using CartReminder.Application.Services;
using CartReminder.Domain.Constants;
using CartReminder.Persistance.Concretes.Services.Common;
using Extension.Application.DTOs.Marketplace;
using Extension.Application.Services.Marketplace;

namespace CartReminder.Persistance.Concretes.Sources;

/// <summary>
/// ikas'ta yarım kalan ödemeler (terk edilmiş sepet). ikas'ta sipariş ödeme tamamlanınca açılır; müşterinin bildiği bir numara
/// yoktur, kayıt ödemenin kimliğiyle tutulur. Kaydın tarihi müşterinin sepetteki son hareketidir.
/// </summary>
public sealed class IkasCartReminderOrderSource(IIkasCheckoutService checkoutService) : ICartReminderOrderSource
{
    /// <inheritdoc />
    public string ProviderCode => CartReminderCodes.SourceProviders.Ikas;

    /// <inheritdoc />
    public bool HasOrderNumber => false;

    /// <inheritdoc />
    public bool CanSendByNumber => false;

    /// <inheritdoc />
    public async Task<IReadOnlyList<CartReminderSourceOrder>> GetUnpaidOrdersAsync(
        Guid companyId, DateTime startUtc, DateTime endUtc, CancellationToken cancellationToken = default)
    {
        var checkouts = await checkoutService.GetAbandonedCheckoutsAsync(companyId, startUtc, endUtc, cancellationToken);
        return checkouts
            .Select(Map)
            .Where(o => o.PaymentState == CartReminderPaymentState.Unpaid)
            .OrderByDescending(o => o.OrderDateUtc)
            .ToList();
    }

    /// <inheritdoc />
    public async Task<CartReminderSourceOrder?> GetOrderAsync(Guid companyId, string orderNumber, CancellationToken cancellationToken = default)
        => await checkoutService.GetCheckoutAsync(companyId, orderNumber, cancellationToken) is { } checkout ? Map(checkout) : null;

    /// <inheritdoc />
    public Task<bool> HasLaterOrderAsync(Guid companyId, CartReminderSourceOrder order, CancellationToken cancellationToken = default)
        => order.CustomerCode is null && order.CustomerEmail is null
            ? Task.FromResult(false)
            : checkoutService.HasOrderAfterAsync(companyId, order.CustomerCode, order.CustomerEmail, order.OrderDateUtc, cancellationToken);

    /// <inheritdoc />
    public Task<bool> HasSmsPermissionAsync(Guid companyId, CartReminderSourceOrder order, CancellationToken cancellationToken = default)
        => order.CustomerCode is { } customerId
            ? checkoutService.HasSmsConsentAsync(companyId, customerId, cancellationToken)
            : Task.FromResult(false);

    /// <inheritdoc />
    public Task<string?> GetSiteUrlAsync(Guid companyId, CancellationToken cancellationToken = default)
        => checkoutService.GetStoreUrlAsync(companyId, cancellationToken);

    private static CartReminderSourceOrder Map(IkasCheckout checkout)
        => new(
            checkout.Id,
            checkout.LastActivityDate,
            CartReminderSourceTexts.CheckoutNotCompleted,
            checkout.IsCompleted
                ? CartReminderPaymentState.Paid
                : checkout.IsClosed ? CartReminderPaymentState.Closed : CartReminderPaymentState.Unpaid,
            CartReminderText.TrimToNull(checkout.CustomerId),
            CartReminderText.TrimToNull(checkout.CustomerName),
            CartReminderText.TrimToNull(checkout.PhoneNumber),
            checkout.TotalPrice > 0 ? Math.Round(checkout.TotalPrice, 2, MidpointRounding.AwayFromZero) : null,
            CartReminderText.TrimToNull(checkout.CurrencyCode),
            CartReminderText.TrimToNull(checkout.CheckoutUrl),
            DisplayNumber: null,
            CustomerEmail: CartReminderText.TrimToNull(checkout.Email));
}
