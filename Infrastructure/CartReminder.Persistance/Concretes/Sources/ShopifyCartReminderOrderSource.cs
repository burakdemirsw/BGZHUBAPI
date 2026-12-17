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
/// Shopify'da yarım kalan ödemeler (abandoned checkout). Shopify'da sipariş ödeme tamamlanınca açılır; kayıt ödemenin kimliğiyle
/// tutulur, panelde mağazanın gördüğü numara ("#123…") gösterilir. Müşteri o numarayı bilmediği için SMS'e yazılmaz.
/// </summary>
public sealed class ShopifyCartReminderOrderSource(IShopifyCheckoutService checkoutService) : ICartReminderOrderSource
{
    /// <inheritdoc />
    public string ProviderCode => CartReminderCodes.SourceProviders.Shopify;

    /// <inheritdoc />
    public bool HasOrderNumber => false;

    /// <inheritdoc />
    public bool CanSendByNumber => true;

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
    /// <remarks>Panelde yazılan "#123…" numarası da ödemenin kimliğidir; ikisi de aynı aramaya gider.</remarks>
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

    private static CartReminderSourceOrder Map(ShopifyCheckout checkout)
        => new(
            checkout.Id,
            checkout.CreatedAt,
            CartReminderSourceTexts.CheckoutNotCompleted,
            checkout.CompletedAt is null ? CartReminderPaymentState.Unpaid : CartReminderPaymentState.Paid,
            CartReminderText.TrimToNull(checkout.CustomerId),
            CartReminderText.TrimToNull(checkout.CustomerName),
            CartReminderText.TrimToNull(checkout.PhoneNumber),
            checkout.TotalPrice > 0 ? Math.Round(checkout.TotalPrice, 2, MidpointRounding.AwayFromZero) : null,
            CartReminderText.TrimToNull(checkout.CurrencyCode),
            CartReminderText.TrimToNull(checkout.CheckoutUrl),
            DisplayNumber: CartReminderText.TrimToNull(checkout.Name),
            CustomerEmail: CartReminderText.TrimToNull(checkout.Email));
}
