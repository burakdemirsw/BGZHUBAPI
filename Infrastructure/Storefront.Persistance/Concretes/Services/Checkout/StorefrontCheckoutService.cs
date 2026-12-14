using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Domain.Exceptions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Storefront.Application.DTOs.Chat;
using Storefront.Application.DTOs.Order;
using Storefront.Application.Repositories;
using Storefront.Application.Services;
using Storefront.Domain.Constants;
using Storefront.Domain.Entities;
using Storefront.Domain.Exceptions;
using Storefront.Persistance.Concretes.Services.CartReminder;
using Storefront.Persistance.Concretes.Services.Chat;
using Storefront.Persistance.Concretes.Services.Common;
using Storefront.Persistance.Concretes.Services.ProductAlert;

namespace Storefront.Persistance.Concretes.Services.Checkout;

/// <inheritdoc />
public class StorefrontCheckoutService(
    IStorefrontRepository<StorefrontCart> cartRepository,
    IStorefrontCustomerService customerService,
    IStorefrontMemberService memberService,
    IStorefrontPhoneVerificationService phoneVerification,
    IStorefrontPaymentMethodService paymentMethodService,
    IStorefrontOrderPlacementService orderPlacement,
    IStorefrontCouponService couponService,
    ILogger<StorefrontCheckoutService> logger) : IStorefrontCheckoutService
{
    private static readonly HashSet<string> Actions = new(StringComparer.Ordinal)
    {
        StorefrontCodes.ChatActions.StartCheckout,
        StorefrontCodes.ChatActions.SaveCustomer,
        StorefrontCodes.ChatActions.UseSavedCustomer,
        StorefrontCodes.ChatActions.VerifyPhone,
        StorefrontCodes.ChatActions.ResendCode,
        StorefrontCodes.ChatActions.SaveAddress,
        StorefrontCodes.ChatActions.UseSavedAddress,
        StorefrontCodes.ChatActions.NewAddress,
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
            StorefrontCodes.ChatActions.StartCheckout => await StartCheckoutAsync(widget, session, cart, client, cancellationToken),
            StorefrontCodes.ChatActions.SaveCustomer => await SaveCustomerAsync(widget, session, cart, request, client, cancellationToken),
            StorefrontCodes.ChatActions.UseSavedCustomer => await UseSavedCustomerAsync(widget, session, cart, cancellationToken),
            StorefrontCodes.ChatActions.VerifyPhone => await VerifyPhoneAsync(widget, session, cart, request, cancellationToken),
            StorefrontCodes.ChatActions.ResendCode => await ResendCodeAsync(widget, session, cart, cancellationToken),
            StorefrontCodes.ChatActions.SaveAddress => await SaveAddressAsync(widget, session, cart, request, cancellationToken),
            StorefrontCodes.ChatActions.UseSavedAddress => await UseSavedAddressAsync(widget, session, cart, request, cancellationToken),
            StorefrontCodes.ChatActions.NewAddress => await NewAddressAsync(widget, session, cancellationToken),
            StorefrontCodes.ChatActions.SelectPayment => await SelectPaymentAsync(widget, session, cart, request, cancellationToken),
            StorefrontCodes.ChatActions.EditCustomer => await EditCustomerAsync(widget, session, cancellationToken),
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
        StorefrontWidget widget, StorefrontChatSession session, StorefrontCart cart, StorefrontClientContext client, CancellationToken cancellationToken)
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

        // Sohbet başında üye aranamadıysa (site cevap vermedi, sohbet daha önce başladı) form istemeden önce bir kez daha bakılır.
        await memberService.RecognizeAsync(widget, session, client.Ip, cancellationToken);
        return await NextStepAsync(widget, session, cart, null, "Stok kontrol edildi, ürünleriniz stokta.", cancellationToken, stock);
    }

    private async Task<StorefrontActionResult> SaveCustomerAsync(
        StorefrontWidget widget, StorefrontChatSession session, StorefrontCart cart, StorefrontChatActionRequest request, StorefrontClientContext client, CancellationToken cancellationToken)
    {
        var customer = await customerService.SaveCheckoutCustomerAsync(widget.CompanyId, request.Customer, client.Ip, cancellationToken);
        session.CustomerId = customer.Id;
        // Bilgileri ziyaretçi kendisi yazdı; artık açık gösterilebilir (kayıtlı adres sepetteki işaretiyle maskeli kalır).
        session.IsCustomerRecognized = false;
        AssignCustomer(cart, customer);
        var mobile = customerService.GetMobile(customer)!;
        if (request.Customer is { AcceptsAdvertSms: true })
            StorefrontAdvertSmsConsent.Accept(session, mobile);
        await cartRepository.SaveChangesAsync();

        // Müşteri sipariş beklenmeden e-ticaret sitesinde açılır (doğrulama açıksa kod girildikten sonra).
        if (!widget.IsPhoneVerificationEnabled || phoneVerification.IsVerified(session, mobile))
            await TryEnsureCustomerAsync(widget, customer, cancellationToken);

        return await NextStepAsync(widget, session, cart, customer, "Bilgileriniz kaydedildi.", cancellationToken);
    }

    /// <summary>Ziyaretçi sitedeki kayıtlı bilgileriyle devam ediyor; bilgiler sunucudadır, istekte yalnız onayı gelir.</summary>
    private async Task<StorefrontActionResult> UseSavedCustomerAsync(
        StorefrontWidget widget, StorefrontChatSession session, StorefrontCart cart, CancellationToken cancellationToken)
    {
        var customer = await RequireCustomerAsync(session, cancellationToken);
        RequireVerified(widget, session, customer);
        if (AssignCustomer(cart, customer))
            await cartRepository.SaveChangesAsync();

        return await NextStepAsync(widget, session, cart, customer, null, cancellationToken);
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

        var card = await phoneVerification.SendCodeAsync(widget, session, mobile, cancellationToken: cancellationToken);
        return new StorefrontActionResult($"{card.MaskedPhone} numarasına yeni bir doğrulama kodu gönderdik.", card);
    }

    private async Task<StorefrontActionResult> SaveAddressAsync(
        StorefrontWidget widget, StorefrontChatSession session, StorefrontCart cart, StorefrontChatActionRequest request, CancellationToken cancellationToken)
    {
        var customer = await RequireCustomerAsync(session, cancellationToken);
        RequireVerified(widget, session, customer);

        // Boş alıcı adı müşterininkiyle doldurulur; ad siteden geldiyse özette açığa çıkmasın diye alıcı yazılmalıdır.
        if (IsCustomerHidden(session, customer)
            && (string.IsNullOrWhiteSpace(request.Address?.RecipientFirstName) || string.IsNullOrWhiteSpace(request.Address.RecipientLastName)))
            throw StorefrontErrors.FieldRequired("Alıcı adı ve soyadı");

        var address = await customerService.SaveShippingAddressAsync(customer, request.Address, cancellationToken);
        AssignCustomer(cart, customer);
        cart.ShippingAddressId = address.Id;
        cart.BillingAddressId = address.Id;
        cart.IsSavedAddress = false;
        cart.UpdatedDate = DateTime.UtcNow;
        await cartRepository.SaveChangesAsync();

        // Adres de siparişten önce üyeye eklenir; olmazsa onayda tekrar denenir.
        await TryEnsureAddressAsync(widget, customer, address, cancellationToken);
        return await NextStepAsync(widget, session, cart, customer, "Adresiniz kaydedildi.", cancellationToken);
    }

    /// <summary>Ziyaretçi kayıtlı adresini seçti; adres sunucuda yeniden bulunur, istekte yalnız seçimi gelir.</summary>
    private async Task<StorefrontActionResult> UseSavedAddressAsync(
        StorefrontWidget widget, StorefrontChatSession session, StorefrontCart cart, StorefrontChatActionRequest request, CancellationToken cancellationToken)
    {
        var customer = await RequireCustomerAsync(session, cancellationToken);
        RequireVerified(widget, session, customer);

        var address = await memberService.UseSavedAddressAsync(widget, customer, request.SavedAddressId, cancellationToken)
            ?? throw StorefrontErrors.SavedAddressUnavailable;
        AssignCustomer(cart, customer);
        cart.ShippingAddressId = address.Id;
        cart.BillingAddressId = address.Id;
        cart.IsSavedAddress = true;
        cart.UpdatedDate = DateTime.UtcNow;
        await cartRepository.SaveChangesAsync();

        return await NextStepAsync(widget, session, cart, customer, "Siparişiniz kayıtlı adresinize gönderilecek.", cancellationToken);
    }

    private async Task<StorefrontActionResult> NewAddressAsync(StorefrontWidget widget, StorefrontChatSession session, CancellationToken cancellationToken)
    {
        var customer = await RequireCustomerAsync(session, cancellationToken);
        RequireVerified(widget, session, customer);
        return new StorefrontActionResult("Teslimat adresinizi girin.", AddressForm(session, customer, null));
    }

    private async Task<StorefrontActionResult> SelectPaymentAsync(
        StorefrontWidget widget, StorefrontChatSession session, StorefrontCart cart, StorefrontChatActionRequest request, CancellationToken cancellationToken)
    {
        var code = request.PaymentMethodCode?.Trim().ToLowerInvariant();
        var payments = await GetPaymentsAsync(widget, cart, cancellationToken);
        if (payments.OverLimit.FirstOrDefault(o => o.Code == code) is { } overLimit)
            throw LimitExceeded(overLimit, cart.CurrencyCode);
        if (code is null || payments.Options.All(o => o.Code != code))
            throw StorefrontErrors.PaymentMethodInvalid;

        cart.PaymentMethodCode = code;
        cart.UpdatedDate = DateTime.UtcNow;
        await cartRepository.SaveChangesAsync();

        return StorefrontPaymentRules.IsSiteCheckout(code)
            ? await OpenSiteCheckoutAsync(widget, session, cart, cancellationToken)
            : await NextStepAsync(widget, session, cart, null, null, cancellationToken);
    }

    /// <summary>
    /// Kartla ödeme: ürünleri widget ziyaretçinin sitedeki sepetine ekler ve sitenin ödeme sayfasını açar. Site, stokta olmayan tek ürün
    /// yüzünden hepsini reddettiği için stok önce kontrol edilir. Sepet açık kalır: ziyaretçi sohbete dönüp başka yöntem seçebilir.
    /// </summary>
    private async Task<StorefrontActionResult> OpenSiteCheckoutAsync(
        StorefrontWidget widget, StorefrontChatSession session, StorefrontCart cart, CancellationToken cancellationToken)
    {
        var stock = await orderPlacement.CheckStockAsync(widget, cart, cancellationToken);
        if (cart.Lines.Count == 0)
            return StorefrontOrderPlacementService.SoldOutResult(cart, stock);

        var total = StorefrontCartService.ToCard(cart).Total;
        var coupon = await couponService.GetStateAsync(widget, session, cancellationToken);
        return new StorefrontActionResult(
            stock.Changed
                ? "Stok kontrolünde sepetiniz güncellendi. Güncel ürünlerinizi kontrol edin; \"Ödemeye geç\"e basınca sitemizdeki sepetinize eklenir ve ödeme sayfası açılır."
                : "Kartla ödemeyi sitemizin ödeme sayfasında yaparsınız. Ürünleriniz sitemizdeki sepetinize eklenir ve ödeme sayfası açılır.",
            new StorefrontSiteCheckoutCard(
                cart.Lines
                    .OrderBy(l => l.CreatedDate)
                    .Select(l => new StorefrontSiteCheckoutLine(l.ExternalVariantId, l.ProductName, l.VariantDescription, l.Quantity, l.UnitPrice * l.Quantity))
                    .ToList(),
                cart.Lines.Sum(l => l.Quantity),
                total,
                cart.CurrencyCode,
                stock.Notes,
                coupon.OfferedCode));
    }

    private async Task<StorefrontActionResult> EditCustomerAsync(StorefrontWidget widget, StorefrontChatSession session, CancellationToken cancellationToken)
    {
        var customer = session.CustomerId is { } id ? await customerService.GetAsync(id, cancellationToken) : null;
        return new StorefrontActionResult("Bilgilerinizi güncelleyin.", CustomerForm(widget, session, customer));
    }

    private async Task<StorefrontActionResult> EditAddressAsync(
        StorefrontWidget widget, StorefrontChatSession session, StorefrontCart cart, CancellationToken cancellationToken)
    {
        var customer = session.CustomerId is { } id ? await customerService.GetAsync(id, cancellationToken) : null;
        if (customer is null)
            return await NextStepAsync(widget, session, cart, null, null, cancellationToken);

        RequireVerified(widget, session, customer);
        var address = cart.ShippingAddressId is { } addressId && cart.CustomerId == customer.Id
            ? await customerService.GetAddressAsync(customer.Id, addressId, cancellationToken)
            : null;

        // Kayıtlı adres sohbette düzenlenmez: başka bir kayıtlı adres seçilir ya da yeni adres girilir.
        if (!cart.IsSavedAddress)
            return new StorefrontActionResult("Teslimat adresinizi güncelleyin.", AddressForm(session, customer, address));

        return await BuildSavedAddressesAsync(widget, session, customer, address, cancellationToken) is { } saved
            ? new StorefrontActionResult("Siparişinizi hangi adrese gönderelim?", saved)
            : new StorefrontActionResult("Teslimat adresinizi girin.", AddressForm(session, customer, null));
    }

    private async Task<StorefrontActionResult> EditPaymentAsync(StorefrontWidget widget, StorefrontCart cart, CancellationToken cancellationToken)
    {
        var payments = await GetPaymentsAsync(widget, cart, cancellationToken);
        EnsureSelectable(payments, cart.CurrencyCode);
        return new StorefrontActionResult("Ödeme yöntemini seçin.", PaymentCard(widget, cart, payments, cart.PaymentMethodCode));
    }

    /// <summary>
    /// Eksik ilk adımın kartı: (kartla ödeme açıksa ödeme yöntemi →) müşteri bilgisi → (ayar açıksa) telefon doğrulama → sitedeki üyeden tanındıysa kayıtlı
    /// bilgilerinin onayı (doğrulamadan sonra sorulur ki bilgiler açık görünsün) → teslimat adresi (kayıtlı adresi varsa önce o sorulur) → ödeme yöntemi → sipariş özeti. <paramref name="stock"/> bu istekte yapılmış stok kontrolüdür; verilirse özet siteyi yeniden okumaz.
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
        // Kartla ödemede bilgileri site kendi ödeme sayfasında ister; yöntem en başta sorulur ki kart seçecek ziyaretçi formları
        // boşuna doldurmasın.
        var payments = await GetPaymentsAsync(widget, cart, cancellationToken);
        if (payments.Options.Any(o => StorefrontPaymentRules.IsSiteCheckout(o.Code))
            && (StorefrontPaymentRules.IsSiteCheckout(cart.PaymentMethodCode) || payments.Options.All(o => o.Code != cart.PaymentMethodCode)))
            return Result(lead, "Ödemeyi nasıl yapmak istersiniz?", PaymentCard(widget, cart, payments, cart.PaymentMethodCode));

        customer ??= session.CustomerId is { } customerId ? await customerService.GetAsync(customerId, cancellationToken) : null;
        var mobile = customer is null ? null : customerService.GetMobile(customer);
        if (customer is null || mobile is null)
        {
            return Result(lead, "Siparişinizi tamamlamak için ad, soyad, cep telefonu ve e-posta bilgilerinizi girin.", VisitorForm(widget, session));
        }

        if (widget.IsPhoneVerificationEnabled && !phoneVerification.IsVerified(session, mobile))
        {
            if (phoneVerification.HasPendingCode(session, mobile))
                return Result(lead, "Telefonunuza gönderilen 6 haneli kodu girin.", phoneVerification.GetPendingCard(session));

            var code = await phoneVerification.SendCodeAsync(widget, session, mobile, cancellationToken: cancellationToken);
            return Result(lead, $"{code.MaskedPhone} numarasına bir doğrulama kodu gönderdik. Kodu girerek telefonunuzu doğrulayın.", code);
        }

        if (!await IsCustomerConfirmedAsync(session, cart, customer, cancellationToken))
        {
            return Result(lead, "Sitemizde kayıtlı bilgileriniz var. Siparişinize bu bilgilerle devam edelim mi?",
                CustomerForm(widget, session, customer) with { Saved = SavedCustomer(session, customer, mobile) });
        }

        if (AssignCustomer(cart, customer))
            await cartRepository.SaveChangesAsync();

        var address = cart.ShippingAddressId is { } addressId
            ? await customerService.GetAddressAsync(customer.Id, addressId, cancellationToken)
            : await ReusePreviousCheckoutAsync(session, cart, customer, cancellationToken);
        if (address is null)
        {
            return await BuildSavedAddressesAsync(widget, session, customer, null, cancellationToken) is { } saved
                ? Result(lead, saved.Options.Count == 1
                    ? "Kayıtlı bir adresiniz var. Siparişinizi bu adrese gönderelim mi?"
                    : "Kayıtlı adresleriniz var. Siparişinizi hangisine gönderelim?", saved)
                : Result(lead, "Teslimat adresinizi girin.", AddressForm(session, customer, null));
        }

        EnsureSelectable(payments, cart.CurrencyCode);
        if (cart.PaymentMethodCode is null || payments.Options.All(o => o.Code != cart.PaymentMethodCode))
            return Result(lead, "Ödeme yöntemini seçin.", PaymentCard(widget, cart, payments, null));

        var summary = await orderPlacement.BuildSummaryAsync(widget, session, cart, customer, stock, cancellationToken);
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
            .Select(c => new { c.ShippingAddressId, c.IsSavedAddress, c.PaymentMethodCode })
            .FirstOrDefaultAsync(cancellationToken);
        if (previous?.ShippingAddressId is not { } addressId)
            return null;

        var address = await customerService.GetAddressAsync(customer.Id, addressId, cancellationToken);
        if (address is null)
            return null;

        cart.ShippingAddressId = address.Id;
        cart.BillingAddressId = address.Id;
        cart.IsSavedAddress = previous.IsSavedAddress;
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
        cart.IsSavedAddress = false;
        cart.UpdatedDate = DateTime.UtcNow;
        return true;
    }

    /// <summary>
    /// Ziyaretçi bilgilerini bu oturumda yazdı ya da sitedeki kayıtlı bilgileriyle devam etmeyi onayladı (onaylanan müşteri
    /// sepete yazılır). Aynı sohbetteki ikinci siparişte yeniden sorulmaz.
    /// </summary>
    private async Task<bool> IsCustomerConfirmedAsync(
        StorefrontChatSession session, StorefrontCart cart, StorefrontCustomer customer, CancellationToken cancellationToken)
        => !session.IsCustomerRecognized
            || cart.CustomerId == customer.Id
            || await cartRepository.GetWhere(c => c.SessionId == session.Id && c.CustomerId == customer.Id, tracking: false).AnyAsync(cancellationToken);

    private async Task<StorefrontCustomer> RequireCustomerAsync(StorefrontChatSession session, CancellationToken cancellationToken)
        => (session.CustomerId is { } id ? await customerService.GetAsync(id, cancellationToken) : null)
            ?? throw StorefrontErrors.CheckoutCustomerRequired;

    private void RequireVerified(StorefrontWidget widget, StorefrontChatSession session, StorefrontCustomer customer)
    {
        var mobile = customerService.GetMobile(customer) ?? throw StorefrontErrors.CheckoutCustomerRequired;
        if (widget.IsPhoneVerificationEnabled && !phoneVerification.IsVerified(session, mobile))
            throw StorefrontErrors.PhoneVerificationRequired;
    }

    /// <summary>
    /// Müşterinin adı ve e-postası siteden geldi, telefonun ziyaretçiye ait olduğu ise doğrulanmadı: bu bilgiler forma
    /// açık yazılmaz.
    /// </summary>
    private bool IsCustomerHidden(StorefrontChatSession session, StorefrontCustomer customer)
        => session.IsCustomerRecognized && !IsPhoneVerified(session, customer);

    private bool IsPhoneVerified(StorefrontChatSession session, StorefrontCustomer customer)
        => customerService.GetMobile(customer) is { } mobile && phoneVerification.IsVerified(session, mobile);

    /// <summary>Kayıtlı adreslerin seçim kartı (<paramref name="selected"/> sepetteki adres); kayıtlı adres yoksa null.</summary>
    private async Task<StorefrontSavedAddressesCard?> BuildSavedAddressesAsync(
        StorefrontWidget widget, StorefrontChatSession session, StorefrontCustomer customer, StorefrontCustomerAddress? selected, CancellationToken cancellationToken)
    {
        var addresses = await memberService.GetSavedAddressesAsync(widget, customer, cancellationToken);
        if (addresses.Count == 0)
            return null;

        // Sepetteki adres listede sitedeki kimliğiyle ya da (site okunamadıysa) sohbetteki kaydıyla yer alır.
        var selectedSiteId = selected?.Sources.FirstOrDefault(s => s.CompanyExtensionId == widget.CompanyExtensionId)?.ExternalAddressId;
        var selectedPreviousId = selected is null ? null : StorefrontSavedAddress.PreviousId(selected.Id);

        var isVerified = IsPhoneVerified(session, customer);
        return new StorefrontSavedAddressesCard(
            addresses.Select(a =>
            {
                var location = $"{a.District.Trim()} / {a.City.Trim()}";
                return isVerified
                    ? new StorefrontSavedAddressOption(
                        a.Id,
                        string.IsNullOrWhiteSpace(a.Title) ? location : $"{a.Title.Trim()} — {location}",
                        string.IsNullOrWhiteSpace(a.RecipientName) ? a.AddressLine.Trim() : $"{a.RecipientName.Trim()}, {a.AddressLine.Trim()}")
                    : new StorefrontSavedAddressOption(a.Id, location, StorefrontMaskRules.AddressLine(a.AddressLine));
            }).ToList(),
            addresses.FirstOrDefault(a => a.Id == selectedSiteId || a.Id == selectedPreviousId)?.Id);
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

    /// <summary>
    /// Adres formu: kayıtlı adres yoksa alıcı adı ve telefonu müşteri bilgisinden doldurulur. Ad siteden geldiyse ve telefon
    /// doğrulanmadıysa ziyaretçinin sohbet başında yazdığı ad kullanılır (yoksa boş kalır).
    /// </summary>
    private StorefrontAddressFormCard AddressForm(StorefrontChatSession session, StorefrontCustomer customer, StorefrontCustomerAddress? address)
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
        var visitor = VisitorName(session);
        var hidden = IsCustomerHidden(session, customer);
        return new StorefrontAddressFormCard(
            hidden ? visitor?.FirstName : customer.FirstName,
            hidden ? visitor?.LastName : customer.LastName,
            mobile is null ? null : StorefrontContactRules.FormatMobile(mobile),
            null,
            null,
            null,
            null);
    }

    /// <summary>Sohbette sunulan yöntemler; kapıda ödemenin üst limitini aşan sepette o yöntem ayrı tutulur.</summary>
    private async Task<CheckoutPayments> GetPaymentsAsync(StorefrontWidget widget, StorefrontCart cart, CancellationToken cancellationToken)
    {
        var total = StorefrontCartService.ToCard(cart).Total;
        var methods = (await paymentMethodService.GetAvailableAsync(widget, cancellationToken))
            .ToLookup(o => StorefrontCashOnDeliveryRules.IsWithinLimit(o, total));
        return new CheckoutPayments(methods[true].ToList(), methods[false].ToList(), total);
    }

    /// <summary>Seçilebilir en az bir yöntem ister; hepsi üst limite takıldıysa nedeni yazar.</summary>
    private static void EnsureSelectable(CheckoutPayments payments, string currencyCode)
    {
        if (payments.Options.Count == 0)
            throw payments.OverLimit.Count > 0 ? LimitExceeded(payments.OverLimit[0], currencyCode) : StorefrontErrors.PaymentMethodInvalid;
    }

    private static AppException LimitExceeded(StorefrontPaymentMethodOption option, string currencyCode)
        => StorefrontErrors.PaymentLimitExceeded(option.Name, StorefrontProductAlertRules.PriceText(option.MaxOrderAmount ?? 0, currencyCode));

    /// <summary>Options seçilebilen, OverLimit sepet tutarı (ProductTotal) üst limitini aştığı için seçilemeyen yöntemlerdir.</summary>
    private sealed record CheckoutPayments(
        IReadOnlyList<StorefrontPaymentMethodOption> Options, IReadOnlyList<StorefrontPaymentMethodOption> OverLimit, decimal ProductTotal);

    private static string CashOnDeliveryDescription(StorefrontPaymentMethodOption option, StorefrontCart cart, decimal productTotal)
    {
        var fee = StorefrontCashOnDeliveryRules.GetFee(option, productTotal);
        return fee > 0
            ? $"Ödemeyi siparişi teslim alırken yaparsınız. Siparişe {StorefrontProductAlertRules.PriceText(fee, cart.CurrencyCode)} kapıda ödeme ücreti eklenir."
            : "Ödemeyi siparişi teslim alırken yaparsınız.";
    }

    private static StorefrontPaymentOptionsCard PaymentCard(StorefrontWidget widget, StorefrontCart cart, CheckoutPayments payments, string? selectedCode)
        => new(
            payments.Options.Select(o => new StorefrontPaymentOption(
                    o.Code,
                    o.Name,
                    o.Code switch
                    {
                        StorefrontCodes.PaymentMethods.BankTransfer => widget.BankTransferInfo,
                        StorefrontCodes.PaymentMethods.CardOnline => "Ürünleriniz sitemizdeki sepetinize eklenir, ödemeyi sitemizin ödeme sayfasında yaparsınız.",
                        _ => o.IsCashOnDelivery ? CashOnDeliveryDescription(o, cart, payments.ProductTotal) : null,
                    }))
                .ToList(),
            selectedCode,
            payments.OverLimit.Count == 0
                ? null
                : string.Join(" ", payments.OverLimit.Select(o =>
                    $"{o.Name} en fazla {StorefrontProductAlertRules.PriceText(o.MaxOrderAmount ?? 0, cart.CurrencyCode)} tutarındaki siparişlerde kullanılabilir.")));

    private static StorefrontActionResult Result(string? lead, string text, StorefrontChatCard card)
        => new(lead is null ? text : $"{lead} {text}", card);

    /// <summary>
    /// Müşteri formu, müşterinin bilgileriyle dolu. Müşteri yoksa ya da bilgileri ziyaretçiye açık yazılamıyorsa yalnız sohbet
    /// başında yazılanlarla dolar.
    /// </summary>
    private StorefrontCustomerFormCard CustomerForm(StorefrontWidget widget, StorefrontChatSession session, StorefrontCustomer? customer)
    {
        if (customer is null || IsCustomerHidden(session, customer))
            return VisitorForm(widget, session);

        var mobile = customerService.GetMobile(customer);
        return new StorefrontCustomerFormCard(
            customer.FirstName,
            customer.LastName,
            mobile is null ? null : StorefrontContactRules.FormatMobile(mobile),
            customerService.GetEmail(customer),
            AsksAdvertSms(widget, session));
    }

    /// <summary>Önerilen kayıtlı bilgiler; telefon doğrulanmadıysa ad ve e-posta maskelidir.</summary>
    private StorefrontSavedCustomer SavedCustomer(StorefrontChatSession session, StorefrontCustomer customer, string mobile)
    {
        var name = $"{customer.FirstName} {customer.LastName}";
        var email = customerService.GetEmail(customer);
        var isHidden = IsCustomerHidden(session, customer);
        return new StorefrontSavedCustomer(
            isHidden ? StorefrontMaskRules.Name(name) : name,
            StorefrontContactRules.FormatMobile(mobile),
            isHidden && email is not null ? StorefrontMaskRules.Email(email) : email);
    }

    /// <summary>Müşteri formu, sohbet başında yazılan ad soyad ve telefonla dolu gelir.</summary>
    private static StorefrontCustomerFormCard VisitorForm(StorefrontWidget widget, StorefrontChatSession session)
    {
        var name = VisitorName(session);
        return new StorefrontCustomerFormCard(name?.FirstName, name?.LastName, VisitorPhone(session), null, AsksAdvertSms(widget, session));
    }

    private static bool AsksAdvertSms(StorefrontWidget widget, StorefrontChatSession session)
        => StorefrontAdvertSmsConsent.IsAsked(widget) && session.AdvertSmsPhone is null;

    private static (string FirstName, string LastName)? VisitorName(StorefrontChatSession session)
        => StorefrontContactRules.SplitName(session.VisitorName, StorefrontContactRules.MaxNamePartLength);

    /// <summary>Sohbet başında girilen telefon ("0532 123 45 67").</summary>
    private static string? VisitorPhone(StorefrontChatSession session)
        => string.IsNullOrEmpty(session.VisitorPhone) ? null : StorefrontContactRules.FormatMobile(session.VisitorPhone);
}
