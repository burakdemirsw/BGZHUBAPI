using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Storefront.Application.DTOs.Chat;
using Storefront.Application.DTOs.Order;
using Storefront.Application.Repositories;
using Storefront.Application.Services;
using Storefront.Domain.Constants;
using Storefront.Domain.Entities;
using Storefront.Domain.Exceptions;
using Storefront.Persistance.Concretes.Services.Chat;
using Storefront.Persistance.Concretes.Services.Common;

namespace Storefront.Persistance.Concretes.Services.Checkout;

/// <inheritdoc />
public class StorefrontCheckoutService(
    IStorefrontRepository<StorefrontCart> cartRepository,
    IStorefrontCustomerService customerService,
    IStorefrontPhoneVerificationService phoneVerification,
    IStorefrontPaymentMethodService paymentMethodService,
    IStorefrontOrderPlacementService orderPlacement,
    ILogger<StorefrontCheckoutService> logger) : IStorefrontCheckoutService
{
    private static readonly HashSet<string> Actions = new(StringComparer.Ordinal)
    {
        StorefrontCodes.ChatActions.StartCheckout,
        StorefrontCodes.ChatActions.SaveCustomer,
        StorefrontCodes.ChatActions.VerifyPhone,
        StorefrontCodes.ChatActions.ResendCode,
        StorefrontCodes.ChatActions.SaveAddress,
        StorefrontCodes.ChatActions.SelectPayment,
        StorefrontCodes.ChatActions.ConfirmOrder,
        StorefrontCodes.ChatActions.EditCustomer,
        StorefrontCodes.ChatActions.EditAddress,
        StorefrontCodes.ChatActions.EditPayment,
    };

    /// <inheritdoc />
    public bool CanHandle(string action) => Actions.Contains(action);

    /// <inheritdoc />
    public async Task<StorefrontActionResult> HandleAsync(
        string action,
        StorefrontWidget widget,
        StorefrontChatSession session,
        StorefrontChatActionRequest request,
        StorefrontClientContext client,
        CancellationToken cancellationToken = default)
    {
        // Onay kendi sepetini okur: sipariş verildikten sonra gelen ikinci tıklamada açık sepet kalmaz, ilk sonucu döner.
        if (action == StorefrontCodes.ChatActions.ConfirmOrder)
            return await orderPlacement.ConfirmAsync(widget, session, request.ConfirmationKey, request.Note, client.Ip, cancellationToken);

        var cart = await cartRepository.GetOpenCartAsync(session.Id, cancellationToken);
        if (cart is null || cart.Lines.Count == 0)
            throw StorefrontErrors.CartEmpty;

        return action switch
        {
            StorefrontCodes.ChatActions.StartCheckout => await StartCheckoutAsync(widget, session, cart, cancellationToken),
            StorefrontCodes.ChatActions.SaveCustomer => await SaveCustomerAsync(widget, session, cart, request, client, cancellationToken),
            StorefrontCodes.ChatActions.VerifyPhone => await VerifyPhoneAsync(widget, session, cart, request, cancellationToken),
            StorefrontCodes.ChatActions.ResendCode => await ResendCodeAsync(widget, session, cart, cancellationToken),
            StorefrontCodes.ChatActions.SaveAddress => await SaveAddressAsync(widget, session, cart, request, cancellationToken),
            StorefrontCodes.ChatActions.SelectPayment => await SelectPaymentAsync(widget, session, cart, request, cancellationToken),
            StorefrontCodes.ChatActions.EditCustomer => await EditCustomerAsync(session, cancellationToken),
            StorefrontCodes.ChatActions.EditAddress => await EditAddressAsync(widget, session, cart, cancellationToken),
            StorefrontCodes.ChatActions.EditPayment => await EditPaymentAsync(widget, cart, cancellationToken),
            _ => throw StorefrontErrors.ActionInvalid(action),
        };
    }

    /// <summary>
    /// "Siparişi tamamla": bilgiler istenmeden ve doğrulama kodu gönderilmeden önce stok kontrol edilir. Sepet değiştiyse
    /// ilerlenmez; ziyaretçi güncel sepeti nedeniyle görüp düğmeye yeniden basar.
    /// </summary>
    private async Task<StorefrontActionResult> StartCheckoutAsync(
        StorefrontWidget widget, StorefrontChatSession session, StorefrontCart cart, CancellationToken cancellationToken)
    {
        var stock = await orderPlacement.CheckStockAsync(widget, cart, cancellationToken);
        if (cart.Lines.Count == 0)
            return StorefrontOrderPlacementService.SoldOutResult(cart, stock);
        if (stock.Changed)
        {
            return new StorefrontActionResult(
                "Stok kontrolünde sepetiniz güncellendi. Güncel sepetinizi kontrol edin; devam etmek için yeniden \"Siparişi tamamla\"ya basın.",
                StorefrontCartService.ToCard(cart) with { Changes = stock.Notes });
        }

        return await NextStepAsync(widget, session, cart, null, "Stok kontrol edildi, ürünleriniz stokta.", cancellationToken, stock);
    }

    private async Task<StorefrontActionResult> SaveCustomerAsync(
        StorefrontWidget widget, StorefrontChatSession session, StorefrontCart cart, StorefrontChatActionRequest request, StorefrontClientContext client, CancellationToken cancellationToken)
    {
        var customer = await customerService.SaveCheckoutCustomerAsync(widget.CompanyId, request.Customer, client.Ip, cancellationToken);
        session.CustomerId = customer.Id;
        AssignCustomer(cart, customer);
        await cartRepository.SaveChangesAsync();

        // Müşteri sipariş beklenmeden e-ticaret sitesinde açılır (doğrulama açıksa kod girildikten sonra).
        var mobile = customerService.GetMobile(customer)!;
        if (!widget.IsPhoneVerificationEnabled || phoneVerification.IsVerified(session, mobile))
            await TryEnsureCustomerAsync(widget, customer, cancellationToken);

        return await NextStepAsync(widget, session, cart, customer, "Bilgileriniz kaydedildi.", cancellationToken);
    }

    private async Task<StorefrontActionResult> VerifyPhoneAsync(
        StorefrontWidget widget, StorefrontChatSession session, StorefrontCart cart, StorefrontChatActionRequest request, CancellationToken cancellationToken)
    {
        var customer = await RequireCustomerAsync(session, cancellationToken);
        var mobile = customerService.GetMobile(customer) ?? throw StorefrontErrors.CheckoutCustomerRequired;
        if (!widget.IsPhoneVerificationEnabled || phoneVerification.IsVerified(session, mobile))
            return await NextStepAsync(widget, session, cart, customer, null, cancellationToken);

        // Kod başka bir numaraya gönderilmişse (bilgiler sonradan değişti) yeni kod gerekir.
        if (!string.Equals(session.PhoneCodePhone, mobile, StringComparison.Ordinal))
            throw StorefrontErrors.VerificationCodeExpired;

        await phoneVerification.VerifyAsync(session, request.Code, cancellationToken);
        customerService.ConfirmMobile(customer, mobile);
        await cartRepository.SaveChangesAsync();

        await TryEnsureCustomerAsync(widget, customer, cancellationToken);
        return await NextStepAsync(widget, session, cart, customer, "Telefonunuz doğrulandı.", cancellationToken);
    }

    private async Task<StorefrontActionResult> ResendCodeAsync(
        StorefrontWidget widget, StorefrontChatSession session, StorefrontCart cart, CancellationToken cancellationToken)
    {
        var customer = await RequireCustomerAsync(session, cancellationToken);
        var mobile = customerService.GetMobile(customer) ?? throw StorefrontErrors.CheckoutCustomerRequired;
        if (!widget.IsPhoneVerificationEnabled || phoneVerification.IsVerified(session, mobile))
            return await NextStepAsync(widget, session, cart, customer, null, cancellationToken);

        var card = await phoneVerification.SendCodeAsync(widget, session, mobile, cancellationToken);
        return new StorefrontActionResult($"{card.MaskedPhone} numarasına yeni bir doğrulama kodu gönderdik.", card);
    }

    private async Task<StorefrontActionResult> SaveAddressAsync(
        StorefrontWidget widget, StorefrontChatSession session, StorefrontCart cart, StorefrontChatActionRequest request, CancellationToken cancellationToken)
    {
        var customer = await RequireCustomerAsync(session, cancellationToken);
        RequireVerified(widget, session, customer);

        var address = await customerService.SaveShippingAddressAsync(customer, request.Address, cancellationToken);
        AssignCustomer(cart, customer);
        cart.ShippingAddressId = address.Id;
        cart.BillingAddressId = address.Id;
        cart.UpdatedDate = DateTime.UtcNow;
        await cartRepository.SaveChangesAsync();

        // Adres de siparişten önce üyeye eklenir; olmazsa onayda tekrar denenir.
        await TryEnsureAddressAsync(widget, customer, address, cancellationToken);
        return await NextStepAsync(widget, session, cart, customer, "Adresiniz kaydedildi.", cancellationToken);
    }

    private async Task<StorefrontActionResult> SelectPaymentAsync(
        StorefrontWidget widget, StorefrontChatSession session, StorefrontCart cart, StorefrontChatActionRequest request, CancellationToken cancellationToken)
    {
        var customer = await RequireCustomerAsync(session, cancellationToken);
        RequireVerified(widget, session, customer);

        var code = request.PaymentMethodCode?.Trim().ToLowerInvariant();
        var options = await paymentMethodService.GetAvailableAsync(widget, cancellationToken);
        if (code is null || options.All(o => o.Code != code))
            throw StorefrontErrors.PaymentMethodInvalid;

        cart.PaymentMethodCode = code;
        cart.UpdatedDate = DateTime.UtcNow;
        await cartRepository.SaveChangesAsync();

        return await NextStepAsync(widget, session, cart, customer, null, cancellationToken);
    }

    /// <summary>Müşteri formu; yalnız bu oturumda girilen bilgilerle doldurulur.</summary>
    private async Task<StorefrontActionResult> EditCustomerAsync(StorefrontChatSession session, CancellationToken cancellationToken)
    {
        var customer = session.CustomerId is { } id ? await customerService.GetAsync(id, cancellationToken) : null;
        var mobile = customer is null ? null : customerService.GetMobile(customer);
        var card = customer is null
            ? new StorefrontCustomerFormCard(null, null, VisitorPhone(session), null)
            : new StorefrontCustomerFormCard(
                customer.FirstName,
                customer.LastName,
                mobile is null ? null : StorefrontContactRules.FormatMobile(mobile),
                customerService.GetEmail(customer));
        return new StorefrontActionResult("Bilgilerinizi güncelleyin.", card);
    }

    private async Task<StorefrontActionResult> EditAddressAsync(
        StorefrontWidget widget, StorefrontChatSession session, StorefrontCart cart, CancellationToken cancellationToken)
    {
        var customer = session.CustomerId is { } id ? await customerService.GetAsync(id, cancellationToken) : null;
        if (customer is null)
            return await NextStepAsync(widget, session, cart, null, null, cancellationToken);

        var address = cart.ShippingAddressId is { } addressId && cart.CustomerId == customer.Id
            ? await customerService.GetAddressAsync(customer.Id, addressId, cancellationToken)
            : null;
        return new StorefrontActionResult("Teslimat adresinizi güncelleyin.", AddressForm(customer, address));
    }

    private async Task<StorefrontActionResult> EditPaymentAsync(StorefrontWidget widget, StorefrontCart cart, CancellationToken cancellationToken)
    {
        var options = await paymentMethodService.GetAvailableAsync(widget, cancellationToken);
        if (options.Count == 0)
            throw StorefrontErrors.PaymentMethodInvalid;
        return new StorefrontActionResult("Ödeme yöntemini seçin.", PaymentCard(widget, options, cart.PaymentMethodCode));
    }

    /// <summary>
    /// Eksik ilk adımın kartı: müşteri bilgisi → (ayar açıksa) telefon doğrulama → teslimat adresi → ödeme yöntemi →
    /// sipariş özeti. <paramref name="stock"/> bu istekte yapılmış stok kontrolüdür; verilirse özet siteyi yeniden okumaz.
    /// </summary>
    private async Task<StorefrontActionResult> NextStepAsync(
        StorefrontWidget widget,
        StorefrontChatSession session,
        StorefrontCart cart,
        StorefrontCustomer? customer,
        string? lead,
        CancellationToken cancellationToken,
        StorefrontStockCheck? stock = null)
    {
        customer ??= session.CustomerId is { } customerId ? await customerService.GetAsync(customerId, cancellationToken) : null;
        var mobile = customer is null ? null : customerService.GetMobile(customer);
        if (customer is null || mobile is null)
        {
            return Result(lead, "Siparişinizi tamamlamak için ad, soyad, cep telefonu ve e-posta bilgilerinizi girin.",
                new StorefrontCustomerFormCard(null, null, VisitorPhone(session), null));
        }

        if (widget.IsPhoneVerificationEnabled && !phoneVerification.IsVerified(session, mobile))
        {
            if (phoneVerification.HasPendingCode(session, mobile))
                return Result(lead, "Telefonunuza gönderilen 6 haneli kodu girin.", phoneVerification.GetPendingCard(session));

            var code = await phoneVerification.SendCodeAsync(widget, session, mobile, cancellationToken);
            return Result(lead, $"{code.MaskedPhone} numarasına bir doğrulama kodu gönderdik. Kodu girerek telefonunuzu doğrulayın.", code);
        }

        if (AssignCustomer(cart, customer))
            await cartRepository.SaveChangesAsync();

        var address = cart.ShippingAddressId is { } addressId
            ? await customerService.GetAddressAsync(customer.Id, addressId, cancellationToken)
            : await ReusePreviousCheckoutAsync(session, cart, customer, cancellationToken);
        if (address is null)
            return Result(lead, "Teslimat adresinizi girin.", AddressForm(customer, null));

        var options = await paymentMethodService.GetAvailableAsync(widget, cancellationToken);
        if (options.Count == 0)
            throw StorefrontErrors.PaymentMethodInvalid;
        if (cart.PaymentMethodCode is null || options.All(o => o.Code != cart.PaymentMethodCode))
            return Result(lead, "Ödeme yöntemini seçin.", PaymentCard(widget, options, null));

        var summary = await orderPlacement.BuildSummaryAsync(widget, cart, customer, stock, cancellationToken);
        return Result(lead, summary.Text, summary.Card);
    }

    /// <summary>
    /// Aynı sohbette ikinci sipariş: önceki sepetin adresi ve ödeme yöntemi yeni sepete alınır (özette düzenlenebilir).
    /// Yalnız bu oturumda girilmiş bilgi kullanılır.
    /// </summary>
    private async Task<StorefrontCustomerAddress?> ReusePreviousCheckoutAsync(
        StorefrontChatSession session, StorefrontCart cart, StorefrontCustomer customer, CancellationToken cancellationToken)
    {
        var previous = await cartRepository
            .GetWhere(c => c.SessionId == session.Id && c.Id != cart.Id && c.CustomerId == customer.Id && c.ShippingAddressId != null, tracking: false)
            .OrderByDescending(c => c.UpdatedDate)
            .Select(c => new { c.ShippingAddressId, c.PaymentMethodCode })
            .FirstOrDefaultAsync(cancellationToken);
        if (previous?.ShippingAddressId is not { } addressId)
            return null;

        var address = await customerService.GetAddressAsync(customer.Id, addressId, cancellationToken);
        if (address is null)
            return null;

        cart.ShippingAddressId = address.Id;
        cart.BillingAddressId = address.Id;
        cart.PaymentMethodCode ??= previous.PaymentMethodCode;
        cart.UpdatedDate = DateTime.UtcNow;
        await cartRepository.SaveChangesAsync();
        return address;
    }

    /// <summary>Sepeti müşteriye bağlar; müşteri değiştiyse önceki müşterinin adresi sepetten kaldırılır. Değiştiyse true.</summary>
    private static bool AssignCustomer(StorefrontCart cart, StorefrontCustomer customer)
    {
        if (cart.CustomerId == customer.Id)
            return false;

        cart.CustomerId = customer.Id;
        cart.ShippingAddressId = null;
        cart.BillingAddressId = null;
        cart.UpdatedDate = DateTime.UtcNow;
        return true;
    }

    private async Task<StorefrontCustomer> RequireCustomerAsync(StorefrontChatSession session, CancellationToken cancellationToken)
        => (session.CustomerId is { } id ? await customerService.GetAsync(id, cancellationToken) : null)
            ?? throw StorefrontErrors.CheckoutCustomerRequired;

    private void RequireVerified(StorefrontWidget widget, StorefrontChatSession session, StorefrontCustomer customer)
    {
        var mobile = customerService.GetMobile(customer) ?? throw StorefrontErrors.CheckoutCustomerRequired;
        if (widget.IsPhoneVerificationEnabled && !phoneVerification.IsVerified(session, mobile))
            throw StorefrontErrors.PhoneVerificationRequired;
    }

    /// <summary>Müşteriyi e-ticaret sitesinde açmayı dener; olmazsa sipariş onayında tekrar denenir.</summary>
    private async Task TryEnsureCustomerAsync(StorefrontWidget widget, StorefrontCustomer customer, CancellationToken cancellationToken)
    {
        try
        {
            await customerService.EnsureSourceCustomerAsync(widget, customer, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Storefront müşterisi e-ticaret sitesinde açılamadı, onayda tekrar denenecek: CustomerId={CustomerId}", customer.Id);
        }
    }

    private async Task TryEnsureAddressAsync(StorefrontWidget widget, StorefrontCustomer customer, StorefrontCustomerAddress address, CancellationToken cancellationToken)
    {
        try
        {
            await customerService.EnsureSourceAddressAsync(widget, customer, address, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Storefront adresi e-ticaret sitesine eklenemedi, onayda tekrar denenecek: AddressId={AddressId}", address.Id);
        }
    }

    /// <summary>Adres formu: kayıtlı adres yoksa alıcı adı ve telefonu müşteri bilgisinden doldurulur.</summary>
    private StorefrontAddressFormCard AddressForm(StorefrontCustomer customer, StorefrontCustomerAddress? address)
    {
        if (address is not null)
        {
            return new StorefrontAddressFormCard(
                address.RecipientFirstName,
                address.RecipientLastName,
                address.RecipientPhone is null ? null : StorefrontContactRules.FormatMobile(address.RecipientPhone),
                address.CityName,
                address.DistrictName,
                address.Address,
                address.ZipCode,
                address.QuarterName);
        }

        var mobile = customerService.GetMobile(customer);
        return new StorefrontAddressFormCard(
            customer.FirstName,
            customer.LastName,
            mobile is null ? null : StorefrontContactRules.FormatMobile(mobile),
            null,
            null,
            null,
            null);
    }

    private static StorefrontPaymentOptionsCard PaymentCard(StorefrontWidget widget, IReadOnlyList<StorefrontPaymentMethodOption> options, string? selectedCode)
        => new(
            options.Select(o => new StorefrontPaymentOption(
                    o.Code,
                    o.Name,
                    o.Code == StorefrontCodes.PaymentMethods.BankTransfer
                        ? widget.BankTransferInfo
                        : o.IsCashOnDelivery ? "Ödemeyi siparişi teslim alırken yaparsınız." : null))
                .ToList(),
            selectedCode);

    private static StorefrontActionResult Result(string? lead, string text, StorefrontChatCard card)
        => new(lead is null ? text : $"{lead} {text}", card);

    /// <summary>Sohbet başında girilen telefon ("0532 123 45 67"); müşteri formu bununla dolu gelir.</summary>
    private static string? VisitorPhone(StorefrontChatSession session)
        => string.IsNullOrEmpty(session.VisitorPhone) ? null : StorefrontContactRules.FormatMobile(session.VisitorPhone);
}
