using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Billing;
using Application.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Storefront.Application.DTOs.Chat;
using Storefront.Application.Repositories;
using Storefront.Application.Services;
using Storefront.Domain.Constants;
using Storefront.Domain.Entities;
using Storefront.Domain.Exceptions;
using Storefront.Persistance.Concretes.Services.Common;

namespace Storefront.Persistance.Concretes.Services.Checkout;

/// <inheritdoc />
public class StorefrontCardPaymentService(
    IStorefrontRepository<StorefrontPaymentAccount> accountRepository,
    IStorefrontRepository<StorefrontPayment> paymentRepository,
    IPayTrClient payTrClient,
    IOptions<StorefrontChatOptions> options,
    ILogger<StorefrontCardPaymentService> logger) : IStorefrontCardPaymentService
{
    /// <summary>PayTR'nin kabul ettiği en uzun e-posta.</summary>
    private const int MaxEmailLength = 100;
    /// <summary>Süresi dolmak üzere olan form yeniden verilmez; müşteri kartını yazarken kapanmasın.</summary>
    private static readonly TimeSpan MinRemaining = TimeSpan.FromMinutes(5);

    private readonly StorefrontChatOptions _options = options.Value;

    /// <inheritdoc />
    public void EnsureReady(StorefrontPaymentCustomer customer)
    {
        if (string.IsNullOrWhiteSpace(customer.Email) || customer.Email.Length > MaxEmailLength || !Ascii.IsValid(customer.Email))
            throw StorefrontErrors.CardPaymentEmailRequired;
        if (string.IsNullOrWhiteSpace(customer.Ip))
            throw StorefrontErrors.CardPaymentUnavailable;
    }

    /// <inheritdoc />
    public async Task<StorefrontCardPaymentCard> StartAsync(StorefrontOrder order, StorefrontPaymentCustomer customer, CancellationToken cancellationToken = default)
    {
        EnsureReady(customer);
        var account = await accountRepository
            .GetWhere(a => a.CompanyId == order.CompanyId && a.ProviderCode == StorefrontCodes.PaymentProviders.PayTr, tracking: false)
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw StorefrontErrors.CardPaymentUnavailable;

        var now = DateTime.UtcNow;
        var usableUntil = now + MinRemaining;
        var open = await paymentRepository
            .GetWhere(p => p.OrderId == order.Id
                && p.StatusCode == StorefrontCodes.PaymentStatuses.Pending
                && p.ConfirmationKey == order.IdempotencyKey
                && p.Amount == order.GrandTotal
                && p.IsTest == account.IsTestMode
                && p.FormUrl != null
                && p.ExpireDate > usableUntil, tracking: false)
            .OrderByDescending(p => p.CreatedDate)
            .FirstOrDefaultAsync(cancellationToken);
        if (open is not null)
            return ToCard(open);

        var payment = new StorefrontPayment
        {
            Id = Guid.NewGuid(),
            CompanyId = order.CompanyId,
            SessionId = order.SessionId,
            OrderId = order.Id,
            ProviderCode = StorefrontCodes.PaymentProviders.PayTr,
            Amount = order.GrandTotal,
            CurrencyCode = order.CurrencyCode,
            StatusCode = StorefrontCodes.PaymentStatuses.Pending,
            ConfirmationKey = order.IdempotencyKey,
            IsTest = account.IsTestMode,
            ExpireDate = now.AddMinutes(_options.PaymentFormMinutes),
            CreatedDate = now,
            UpdatedDate = now,
        };

        var form = await payTrClient.CreateFormAsync(StorefrontPaymentRules.ToPayTr(account), new PayTrFormRequest(
            StorefrontPaymentRules.Reference(payment),
            customer.Email!,
            customer.Ip!,
            customer.FullName,
            "0" + customer.MobilePhone,
            customer.Address,
            "Sipariş",
            payment.Amount,
            $"{_options.ApiBaseUrl.TrimEnd('/')}/storefront-payment/return/{payment.Id}",
            BuildBasket(order),
            account.MaxInstallment,
            _options.PaymentFormMinutes), cancellationToken);
        if (form.Url is null)
        {
            logger.LogWarning("Storefront ödeme formu açılamadı: OrderId={OrderId}, Reason={Reason}", order.Id, form.Error);
            throw StorefrontErrors.CardPaymentUnavailable;
        }

        // Form müşteriye kayıt yazıldıktan sonra verilir; kaydı olmayan ödeme alınmaz.
        payment.FormUrl = form.Url;
        await paymentRepository.AddAsync(payment);
        await paymentRepository.SaveChangesAsync();
        return ToCard(payment);
    }

    private static List<PayTrBasketItem> BuildBasket(StorefrontOrder order)
    {
        var basket = order.Lines
            .Select(l => new PayTrBasketItem(
                l.VariantDescription is null ? l.ProductName : $"{l.ProductName} ({l.VariantDescription})", l.UnitPrice, l.Quantity))
            .ToList();
        if (order.ShippingTotal > 0)
            basket.Add(new PayTrBasketItem("Kargo", order.ShippingTotal, 1));
        return basket;
    }

    private static StorefrontCardPaymentCard ToCard(StorefrontPayment payment)
        => new(payment.FormUrl!, payment.Amount, payment.CurrencyCode, payment.ExpireDate, payment.IsTest);
}
