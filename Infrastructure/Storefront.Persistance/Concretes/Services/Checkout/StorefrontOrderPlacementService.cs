using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Storefront.Application.DTOs.Catalog;
using Storefront.Application.DTOs.Chat;
using Storefront.Application.DTOs.Order;
using Storefront.Application.Repositories;
using Storefront.Application.Services;
using Storefront.Domain.Constants;
using Storefront.Domain.Entities;
using Storefront.Domain.Exceptions;
using Storefront.Persistance.Concretes.Services.Chat;
using Storefront.Persistance.Concretes.Services.Common;
using Storefront.Persistance.Concretes.Services.ProductAlert;

namespace Storefront.Persistance.Concretes.Services.Checkout;

/// <inheritdoc />
public class StorefrontOrderPlacementService(
    IStorefrontRepository<StorefrontCart> cartRepository,
    IStorefrontRepository<StorefrontCartLine> cartLineRepository,
    IStorefrontRepository<StorefrontOrder> orderRepository,
    IStorefrontRepository<StorefrontOrderLine> orderLineRepository,
    IStorefrontRepository<StorefrontPaymentMethod> paymentMethodRepository,
    IStorefrontRepository<StorefrontPayment> paymentRepository,
    IStorefrontRepository<StorefrontWidget> widgetRepository,
    IStorefrontCustomerService customerService,
    IStorefrontPhoneVerificationService phoneVerification,
    IStorefrontPaymentMethodService paymentMethodService,
    IStorefrontCardPaymentService cardPaymentService,
    IStorefrontProductService productService,
    IStorefrontCouponService couponService,
    StorefrontOrderGatewayResolver gatewayResolver,
    IStorefrontTransferFollowUpService transferFollowUpService,
    IStorefrontPushNotifier pushNotifier,
    ILogger<StorefrontOrderPlacementService> logger) : IStorefrontOrderPlacementService
{
    /// <summary>Kargo ücreti hesaplanmaz; sipariş 0 kargo ücretiyle gönderilir (mağaza gerekirse sitede düzeltir).</summary>
    private const decimal ShippingTotal = 0m;
    private const int MaxNoteLength = 500;
    private const int MaxErrorLength = 1000;

    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");

    /// <inheritdoc />
    public async Task<StorefrontStockCheck> CheckStockAsync(StorefrontWidget widget, StorefrontCart cart, CancellationToken cancellationToken = default)
    {
        var stock = await RefreshAsync(widget, cart, cancellationToken);
        if (stock.Changed)
            await cartRepository.SaveChangesAsync();
        return stock;
    }

    /// <inheritdoc />
    public async Task<StorefrontActionResult> BuildSummaryAsync(StorefrontWidget widget, StorefrontChatSession session, StorefrontCart cart, StorefrontCustomer customer, StorefrontStockCheck? stock = null, CancellationToken cancellationToken = default)
    {
        var (address, payment) = await ResolveCheckoutAsync(widget, session, cart, customer, cancellationToken);

        // Özet canlı fiyat ve stokla gösterilir; aynı istekte az önce bakıldıysa site ikinci kez okunmaz.
        stock ??= await CheckStockAsync(widget, cart, cancellationToken);
        if (cart.Lines.Count == 0)
            return SoldOutResult(cart, stock);
        EnsureWithinLimit(cart, payment);
        var coupon = await GetCouponAsync(widget, session, cart, customer, cancellationToken);

        return new StorefrontActionResult(
            stock.Changed
                ? "Stok kontrolünde sepetiniz güncellendi. Siparişinizi kontrol edip onaylayın."
                : "Siparişinizi kontrol edip onaylayın.",
            BuildCard(session, cart, customer, address, payment, stock, coupon));
    }

    /// <inheritdoc />
    public async Task<StorefrontActionResult> ConfirmAsync(
        StorefrontWidget widget,
        StorefrontChatSession session,
        string? confirmationKey,
        string? note,
        string? clientIp,
        CancellationToken cancellationToken = default)
    {
        var key = confirmationKey?.Trim() ?? string.Empty;

        // Aynı onay ikinci kez gelirse (çift tıklama, yeniden gönderim) yeni sipariş açılmaz; ilk siparişin sonucu döner.
        if (key.Length > 0)
        {
            var placed = await orderRepository
                .GetWhere(o => o.SessionId == session.Id && o.IdempotencyKey == key, tracking: false)
                .FirstOrDefaultAsync(cancellationToken);
            if (placed is not null && !await CanConfirmAgainAsync(placed, cancellationToken))
                return await ExistingResultAsync(widget, placed, cancellationToken);
        }

        var cart = await cartRepository.GetOpenCartAsync(session.Id, cancellationToken);
        if (cart is null || cart.Lines.Count == 0)
            throw StorefrontErrors.CartEmpty;

        var customer = session.CustomerId is { } customerId ? await customerService.GetAsync(customerId, cancellationToken) : null;
        var mobile = customer is null ? null : customerService.GetMobile(customer);
        if (customer is null || mobile is null)
            throw StorefrontErrors.CheckoutCustomerRequired;
        if (widget.IsPhoneVerificationEnabled && !phoneVerification.IsVerified(session, mobile))
            throw StorefrontErrors.PhoneVerificationRequired;

        var (address, payment) = await ResolveCheckoutAsync(widget, session, cart, customer, cancellationToken);
        var isCard = payment.Code == StorefrontCodes.PaymentMethods.CardOnline;
        var payer = new StorefrontPaymentCustomer(
            $"{customer.FirstName} {customer.LastName}".Trim(), mobile, customerService.GetEmail(customer), FormatPaymentAddress(address), clientIp);
        if (isCard)
            cardPaymentService.EnsureReady(payer);

        // Sepetin siparişi gönderiliyor ya da gönderildiyse ikinci sipariş açılmaz.
        var order = await orderRepository
            .GetWhere(o => o.CartId == cart.Id)
            .Include(o => o.Lines)
            .FirstOrDefaultAsync(cancellationToken);
        if (order is not null && !await CanConfirmAgainAsync(order, cancellationToken))
            return await ExistingResultAsync(widget, order, cancellationToken);

        // Onay anında stok ve fiyat yeniden okunur (okunamazsa hata); değiştiyse sipariş verilmez, güncel özet döner.
        var stock = await CheckStockAsync(widget, cart, cancellationToken);
        var coupon = cart.Lines.Count == 0 ? null : await GetCouponAsync(widget, session, cart, customer, cancellationToken);
        if (stock.Changed)
        {
            if (cart.Lines.Count == 0)
                return SoldOutResult(cart, stock);
            EnsureWithinLimit(cart, payment);
            return new StorefrontActionResult(
                "Stok kontrolünde sepetinizde değişiklik çıktı; siparişiniz henüz verilmedi. Güncel özeti kontrol edip tekrar onaylayın.",
                BuildCard(session, cart, customer, address, payment, stock, coupon));
        }

        var summary = BuildCard(session, cart, customer, address, payment, stock, coupon);
        if (!string.Equals(summary.ConfirmationKey, key, StringComparison.Ordinal))
            return new StorefrontActionResult("Sipariş özetiniz güncellendi. Kontrol edip tekrar onaylayın.", summary);

        var customerNote = StorefrontContactRules.Optional(note, "Sipariş notu", MaxNoteLength);

        // Sipariş önce "gönderiliyor" (kartla ödemede "ödeme bekleniyor") durumuyla yazılır; dış sisteme gönderim bundan
        // sonra başlar.
        var isNew = order is null;
        order = await PrepareOrderAsync(order, widget, session, cart, customer, address, payment, stock, summary, customerNote, clientIp);
        if (isCard)
            order.StatusCode = StorefrontCodes.OrderStatuses.AwaitingPayment;
        try
        {
            await orderRepository.SaveChangesAsync();
        }
        catch (DbUpdateConcurrencyException ex)
        {
            // Siparişin ödemesi tam bu sırada alındı ya da aynı onay ikinci kez geldi: diğer istek sonuçlandırıyor.
            logger.LogWarning(ex, "Storefront siparişi onaylanırken değişti: OrderId={OrderId}", order.Id);
            throw StorefrontErrors.OrderInProgress;
        }
        catch (DbUpdateException ex) when (isNew)
        {
            // Aynı sepet için eşzamanlı ikinci onay: ilk istek siparişi gönderiyor.
            Detach(order);
            logger.LogWarning(ex, "Storefront siparişi eşzamanlı onaylandı: CartId={CartId}", cart.Id);
            var concurrent = await orderRepository
                .GetWhere(o => o.CartId == cart.Id, tracking: false)
                .FirstOrDefaultAsync(CancellationToken.None);
            if (concurrent is null)
                throw;
            return await ExistingResultAsync(widget, concurrent, CancellationToken.None);
        }

        // Kartla ödemede sipariş siteye ödeme alınınca yazılır (SendPaidAsync).
        if (isCard)
        {
            var card = await cardPaymentService.StartAsync(order, payer, cancellationToken);
            return new StorefrontActionResult(
                "Ödemenizi PayTR'nin güvenli formunda yapın. Ödemeniz alınınca siparişiniz oluşturulacak ve sipariş numaranız buraya yazılacak.",
                card);
        }

        // Ziyaretçi bağlantıyı kesse de gönderim yarıda bırakılmaz: buradan sonrası iptal belirteci almaz.
        return await SendAsync(widget, cart, order, customer, mobile, address, payment);
    }

    /// <summary>
    /// Sepetin siparişi yeniden onaylanabilir mi: oluşturulamamış ya da ödemesi tamamlanmamış sipariş evet. Ödemesi alınmış
    /// sipariş oluşturulamadıysa hayır; müşteri ikinci kez ödemesin, mağaza kendisine döner.
    /// </summary>
    private async Task<bool> CanConfirmAgainAsync(StorefrontOrder order, CancellationToken cancellationToken)
        => order.StatusCode switch
        {
            StorefrontCodes.OrderStatuses.AwaitingPayment => true,
            StorefrontCodes.OrderStatuses.Failed => !IsCard(order) || !await paymentRepository
                .GetWhere(p => p.OrderId == order.Id && p.StatusCode == StorefrontCodes.PaymentStatuses.Paid, tracking: false)
                .AnyAsync(cancellationToken),
            _ => false,
        };

    private static bool IsCard(StorefrontOrder order) => order.PaymentMethodCode == StorefrontCodes.PaymentMethods.CardOnline;

    /// <inheritdoc />
    public async Task<StorefrontActionResult> SendPaidAsync(StorefrontChatSession session, StorefrontOrder order, StorefrontPayment payment)
    {
        var widget = await widgetRepository.GetWhere(w => w.Id == session.WidgetId, tracking: false).FirstOrDefaultAsync();
        var cart = await cartRepository.GetWhere(c => c.Id == order.CartId).FirstOrDefaultAsync();
        var customer = await customerService.GetAsync(order.CustomerId);
        var mobile = customer is null ? null : customerService.GetMobile(customer);
        var address = await customerService.GetAddressAsync(order.CustomerId, order.ShippingAddressId);
        var option = widget is null ? null : await paymentMethodService.GetOptionAsync(widget, order.PaymentMethodCode);
        if (widget is null || cart is null || customer is null || mobile is null || address is null || option is null)
        {
            logger.LogError("Storefront ödemesi alınan siparişin bilgileri eksik: OrderId={OrderId}, Address={HasAddress}, Payment={HasOption}",
                order.Id, address is not null, option is not null);
            return await FailPaidAsync(order, payment, "Siparişin müşteri, adres ya da ödeme yöntemi bilgisi bulunamadı.");
        }

        return await SendAsync(widget, cart, order, customer, mobile, address, option, payment);
    }

    /// <inheritdoc />
    public async Task<StorefrontActionResult> HoldPaidAsync(StorefrontOrder order, StorefrontPayment payment, StorefrontPaidHoldReason reason)
    {
        switch (reason)
        {
            case StorefrontPaidHoldReason.AlreadyPlaced:
                payment.ErrorMessage = "Bu sipariş daha önce verilmişti, bu ödeme fazladan yapıldı; tutarı PayTR Mağaza Paneli'nden iade edin.";
                payment.UpdatedDate = DateTime.UtcNow;
                await paymentRepository.SaveChangesAsync();
                await NotifyPaidProblemAsync(order, payment.ErrorMessage);
                return await PaidHoldResultAsync(order,
                    "Ödemeniz alındı ancak siparişiniz daha önce verilmişti. Mağaza fazladan ödediğiniz tutar için sizinle iletişime geçecek.");

            case StorefrontPaidHoldReason.SendInterrupted:
                order.ErrorMessage = "Ödeme alındı ama siparişin siteye gönderimi yarıda kaldı; sitede açılıp açılmadığını kontrol edin.";
                await CloseOrderAsync(order);
                await NotifyPaidProblemAsync(order, order.ErrorMessage);
                return PendingResult(null, order, await GetPaymentNameAsync(order, CancellationToken.None), uncertain: true);

            default:
                return await FailPaidAsync(order, payment, payment.PaidAmount < payment.Amount
                    ? "Alınan tutar sipariş tutarından az."
                    : "Müşteri, ödeme formu açıkken siparişini değiştirdi; ödeme önceki özet için yapıldı.");
        }
    }

    /// <summary>Ödemesi alınan sipariş siteye yazılamadı: sepet kapanır (yeniden ödenmesin), mağazaya bildirilir.</summary>
    private async Task<StorefrontActionResult> FailPaidAsync(StorefrontOrder order, StorefrontPayment payment, string error)
    {
        var paid = payment.IsTest
            ? "Deneme ödemesi yapıldı"
            : $"Ödeme alındı ({(payment.PaidAmount ?? payment.Amount).ToString("N2", Turkish)} TL)";
        order.StatusCode = StorefrontCodes.OrderStatuses.Failed;
        // Sipariş sonradan başka yöntemle denenmiş olabilir; parayı kartla ödeyen müşteriye yeniden ödetilmez.
        order.PaymentMethodCode = StorefrontCodes.PaymentMethods.CardOnline;
        order.ErrorMessage = Truncate($"{paid} ama sipariş siteye yazılamadı: {error}", MaxErrorLength);
        await CloseOrderAsync(order);
        await NotifyPaidProblemAsync(order, order.ErrorMessage);

        return await PaidHoldResultAsync(order,
            "Ödemeniz alındı ancak siparişiniz henüz oluşturulamadı. Mağaza sizinle iletişime geçecek; lütfen yeniden ödeme yapmayın.");
    }

    /// <summary>Siparişi kaydeder ve sepetini kapatır.</summary>
    private async Task CloseOrderAsync(StorefrontOrder order)
    {
        var now = DateTime.UtcNow;
        order.UpdatedDate = now;
        if (await cartRepository.GetWhere(c => c.Id == order.CartId).FirstOrDefaultAsync() is { } cart)
            CloseCart(cart, now);
        await orderRepository.SaveChangesAsync();
    }

    private async Task<StorefrontActionResult> PaidHoldResultAsync(StorefrontOrder order, string message)
        => new("Ödemeniz alındı.",
            new StorefrontOrderResultCard(
                StorefrontCodes.OrderResultStatuses.Pending,
                null,
                order.GrandTotal,
                order.CurrencyCode,
                await GetPaymentNameAsync(order, CancellationToken.None),
                null,
                message));

    private async Task NotifyPaidProblemAsync(StorefrontOrder order, string? error)
    {
        var customer = await customerService.GetAsync(order.CustomerId);
        await pushNotifier.NotifyPaidOrderProblemAsync(new StorefrontOrderPush(
            order.CompanyId,
            order.Id,
            order.SessionId,
            order.ExternalOrderNumber ?? order.ExternalOrderId,
            order.GrandTotal,
            order.CurrencyCode,
            await GetPaymentNameAsync(order, CancellationToken.None),
            IsBankTransfer: false,
            customer is null ? string.Empty : $"{customer.FirstName} {customer.LastName}".Trim(),
            customer is null ? null : customerService.GetMobile(customer),
            error,
            IsPaid: true), CancellationToken.None);
    }

    /// <summary>Siparişi siteye yazar. <paramref name="paid"/> kartla ödemesi alınmış siparişte doludur.</summary>
    private async Task<StorefrontActionResult> SendAsync(
        StorefrontWidget widget,
        StorefrontCart cart,
        StorefrontOrder order,
        StorefrontCustomer customer,
        string mobile,
        StorefrontCustomerAddress address,
        StorefrontPaymentMethodOption payment,
        StorefrontPayment? paid = null)
    {
        IStorefrontOrderGateway gateway;
        string? externalCustomerId;
        string? externalAddressId;
        try
        {
            gateway = await gatewayResolver.ResolveAsync(widget.CompanyExtensionId, CancellationToken.None);
            externalCustomerId = await customerService.EnsureSourceCustomerAsync(widget, customer, CancellationToken.None);
            externalAddressId = await customerService.EnsureSourceAddressAsync(widget, customer, address, CancellationToken.None);
        }
        catch (Exception ex)
        {
            // Üye / adres yazılamadıysa sipariş gönderilmemiştir; ziyaretçi tekrar deneyebilir.
            logger.LogError(ex, "Storefront siparişi için üye / adres yazılamadı: OrderId={OrderId}", order.Id);
            return await FailAsync(order, customer, mobile, payment, "Üye / adres yazılamadı: " + ex.Message, paid);
        }

        var gatewayOrder = new StorefrontGatewayOrder(
            externalCustomerId,
            new StorefrontGatewayCustomer(customer.FirstName, customer.LastName, mobile, customerService.GetEmail(customer)),
            externalAddressId,
            externalAddressId,
            StorefrontCustomerService.ToGatewayAddress(address, mobile),
            new StorefrontGatewayPayment(payment.Code, payment.ExternalPaymentType, payment.ExternalPaymentOptionId, payment.ExternalBankAccountId, payment.IsCashOnDelivery, order.PaymentFee,
                paid is null ? null : new StorefrontGatewayCardPayment(StorefrontPaymentRules.Reference(paid), paid.IsTest)),
            widget.ShippingCompanyExternalId,
            order.CurrencyCode,
            // Sepet ödeme beklenirken değişmiş olabilir; müşterinin onayladığı satırlar siparişte durur.
            order.Lines
                .Select(l => new StorefrontGatewayOrderLine(l.ExternalProductId, l.ExternalVariantId, l.Quantity, l.UnitPrice, l.VatRate))
                .ToList(),
            order.ProductTotal,
            order.GrandTotal,
            order.CustomerNote,
            widget.OrderSourceName,
            order.DiscountTotal,
            order.CouponCode);

        StorefrontGatewayOrderResult result;
        try
        {
            result = await gateway.CreateOrderAsync(widget.CompanyId, gatewayOrder, CancellationToken.None);
        }
        catch (Exception ex)
        {
            // Sonuç belirsiz (zaman aşımı, bağlantı kopması): sipariş açılmış olabilir, tekrar gönderilmez.
            logger.LogError(ex, "Storefront siparişi gönderildi ama sonuç alınamadı: OrderId={OrderId}", order.Id);
            var now = DateTime.UtcNow;
            order.ErrorMessage = Truncate("Gönderim sonucu alınamadı: " + ex.Message, MaxErrorLength);
            order.UpdatedDate = now;
            CloseCart(cart, now);
            await orderRepository.SaveChangesAsync();
            // Müşteriye mağazanın döneceği söylenir; mağaza bunu telefonundan öğrenir.
            await pushNotifier.NotifyOrderUncertainAsync(ToPush(order, customer, mobile, payment), CancellationToken.None);
            return PendingResult(widget, order, payment.Name, uncertain: true);
        }

        if (!result.Succeeded)
        {
            logger.LogWarning("Storefront siparişi dış sistemde reddedildi: OrderId={OrderId}, Error={Error}", order.Id, result.ErrorMessage);
            return await FailAsync(order, customer, mobile, payment, result.ErrorMessage ?? "Sipariş oluşturulamadı.", paid);
        }

        var sentDate = DateTime.UtcNow;
        order.StatusCode = StorefrontCodes.OrderStatuses.Sent;
        order.ExternalOrderId = Truncate(result.ExternalOrderId, 50);
        order.ExternalOrderNumber = Truncate(result.ExternalOrderNumber, 50);
        order.ErrorMessage = Truncate(result.Warning, MaxErrorLength);
        order.SentDate = sentDate;
        order.UpdatedDate = sentDate;
        CloseCart(cart, sentDate);
        await orderRepository.SaveChangesAsync();
        if (result.ExternalCustomerId is { } placedCustomerId)
            await TryLinkCustomerAsync(widget, customer, placedCustomerId);
        if (result.Warning is not null)
            logger.LogWarning("Storefront siparişi açıldı ama sitede farkı var: OrderId={OrderId}, Warning={Warning}", order.Id, result.Warning);
        // Sitede farkı olan siparişi mağaza önce düzeltir; bu arada müşteriye ödeme mesajı gitmez.
        if (result.Warning is null)
            await transferFollowUpService.StartAsync(widget, order);
        await pushNotifier.NotifyOrderSentAsync(ToPush(order, customer, mobile, payment), CancellationToken.None);

        return SentResult(widget, order, payment.Name, payment.Code);
    }

    /// <summary>Siparişle birlikte açılan üyeyi müşteriye bağlar; bağlanamazsa sipariş etkilenmez, sonraki siparişte yeniden aranır.</summary>
    private async Task TryLinkCustomerAsync(StorefrontWidget widget, StorefrontCustomer customer, string externalCustomerId)
    {
        try
        {
            await customerService.LinkSourceCustomerAsync(widget, customer, externalCustomerId, CancellationToken.None);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Storefront siparişinin sitedeki üyesi kaydedilemedi: CustomerId={CustomerId}", customer.Id);
        }
    }

    /// <summary>Telefon bildiriminin konusu: sipariş, müşteri (ad, telefon) ve ödeme.</summary>
    private static StorefrontOrderPush ToPush(StorefrontOrder order, StorefrontCustomer customer, string mobile, StorefrontPaymentMethodOption payment) =>
        new(order.CompanyId,
            order.Id,
            order.SessionId,
            order.ExternalOrderNumber ?? order.ExternalOrderId,
            order.GrandTotal,
            order.CurrencyCode,
            payment.Name,
            payment.Code == StorefrontCodes.PaymentMethods.BankTransfer,
            $"{customer.FirstName} {customer.LastName}".Trim(),
            mobile,
            order.ErrorMessage,
            IsCard(order));

    /// <summary>Yeni sipariş kaydı açar ya da başarısız olmuş kaydı (sepet başına tek kayıt) yeniden kullanır.</summary>
    private async Task<StorefrontOrder> PrepareOrderAsync(
        StorefrontOrder? order,
        StorefrontWidget widget,
        StorefrontChatSession session,
        StorefrontCart cart,
        StorefrontCustomer customer,
        StorefrontCustomerAddress address,
        StorefrontPaymentMethodOption payment,
        StorefrontStockCheck stock,
        StorefrontOrderSummaryCard summary,
        string? customerNote,
        string? clientIp)
    {
        var now = DateTime.UtcNow;
        if (order is null)
        {
            order = new StorefrontOrder { Id = Guid.NewGuid(), CreatedDate = now };
            await orderRepository.AddAsync(order);
        }
        else
        {
            orderLineRepository.RemoveRange(order.Lines.ToList());
            order.Lines.Clear();
        }

        order.CompanyId = widget.CompanyId;
        order.CompanyExtensionId = widget.CompanyExtensionId;
        order.SessionId = session.Id;
        order.CartId = cart.Id;
        order.CustomerId = customer.Id;
        order.PaymentMethodCode = payment.Code;
        order.ShippingAddressId = address.Id;
        order.BillingAddressId = address.Id;
        order.CurrencyCode = cart.CurrencyCode;
        order.ProductTotal = summary.ProductTotal;
        order.ShippingTotal = ShippingTotal;
        order.PaymentFee = summary.PaymentFee ?? 0m;
        order.DiscountTotal = summary.DiscountTotal ?? 0m;
        order.CouponCode = summary.DiscountTotal is null ? null : summary.CouponCode;
        order.GrandTotal = summary.GrandTotal;
        order.StatusCode = StorefrontCodes.OrderStatuses.Sending;
        order.ExternalOrderId = null;
        order.ExternalOrderNumber = null;
        order.ErrorMessage = null;
        order.SentDate = null;
        order.IdempotencyKey = summary.ConfirmationKey;
        order.CustomerNote = customerNote;
        order.CreatedIp = Truncate(clientIp, 45);
        order.UpdatedDate = now;

        foreach (var line in cart.Lines.OrderBy(l => l.CreatedDate))
        {
            var orderLine = new StorefrontOrderLine
            {
                Id = Guid.NewGuid(),
                OrderId = order.Id,
                ExternalProductId = line.ExternalProductId,
                ExternalVariantId = line.ExternalVariantId,
                Barcode = line.Barcode,
                StockCode = line.StockCode,
                ProductName = line.ProductName,
                VariantDescription = line.VariantDescription,
                Quantity = line.Quantity,
                UnitPrice = line.UnitPrice,
                VatRate = stock.VatRates.GetValueOrDefault(line.Id),
                LineTotal = line.UnitPrice * line.Quantity,
                CreatedDate = now,
                UpdatedDate = now,
            };
            await orderLineRepository.AddAsync(orderLine);
            // EF satırı siparişin listesine kendisi eklemiş olabilir; iki kez duran satır siteye iki kez gider.
            if (!order.Lines.Contains(orderLine))
                order.Lines.Add(orderLine);
        }

        return order;
    }

    private async Task<StorefrontActionResult> FailAsync(
        StorefrontOrder order,
        StorefrontCustomer customer,
        string mobile,
        StorefrontPaymentMethodOption payment,
        string error,
        StorefrontPayment? paid)
    {
        if (paid is not null)
            return await FailPaidAsync(order, paid, error);

        var now = DateTime.UtcNow;
        order.StatusCode = StorefrontCodes.OrderStatuses.Failed;
        order.ErrorMessage = Truncate(error, MaxErrorLength);
        order.UpdatedDate = now;
        await orderRepository.SaveChangesAsync();
        await pushNotifier.NotifyOrderFailedAsync(ToPush(order, customer, mobile, payment), CancellationToken.None);

        return new StorefrontActionResult(
            "Siparişiniz şu anda oluşturulamadı.",
            new StorefrontOrderResultCard(
                StorefrontCodes.OrderResultStatuses.Failed,
                null,
                order.GrandTotal,
                order.CurrencyCode,
                payment.Name,
                null,
                "Siparişiniz oluşturulamadı. Biraz sonra tekrar deneyebilir ya da mağazayla iletişime geçebilirsiniz."));
    }

    /// <summary>Daha önce onaylanmış siparişin sonucu (gönderildi / gönderiliyor / ödemesi alındı ama oluşturulamadı).</summary>
    private async Task<StorefrontActionResult> ExistingResultAsync(StorefrontWidget widget, StorefrontOrder order, CancellationToken cancellationToken)
    {
        var paymentName = await GetPaymentNameAsync(order, cancellationToken);
        return order.StatusCode switch
        {
            StorefrontCodes.OrderStatuses.Sent => SentResult(widget, order, paymentName, order.PaymentMethodCode),
            // Eşzamanlı ikinci onay: ödeme formunu ilk istek açıyor.
            StorefrontCodes.OrderStatuses.AwaitingPayment => throw StorefrontErrors.OrderInProgress,
            _ => PendingResult(widget, order, paymentName, uncertain: order.ErrorMessage is not null),
        };
    }

    private async Task<string> GetPaymentNameAsync(StorefrontOrder order, CancellationToken cancellationToken)
        => await paymentMethodRepository
            .GetWhere(m => m.Code == order.PaymentMethodCode, tracking: false)
            .Select(m => m.Description)
            .FirstOrDefaultAsync(cancellationToken) ?? order.PaymentMethodCode;

    private static StorefrontActionResult SentResult(StorefrontWidget widget, StorefrontOrder order, string paymentName, string paymentCode)
    {
        var number = order.ExternalOrderNumber ?? order.ExternalOrderId;
        var isBankTransfer = paymentCode == StorefrontCodes.PaymentMethods.BankTransfer;
        var message = new StringBuilder("Siparişiniz alındı.");
        if (!string.IsNullOrWhiteSpace(number))
            message.Append($" Sipariş numaranız: {number}.");
        message.Append(paymentCode switch
        {
            StorefrontCodes.PaymentMethods.BankTransfer => " Ödemeyi aşağıdaki hesaba havale / EFT ile yapabilirsiniz; açıklamaya sipariş numaranızı yazın.",
            StorefrontCodes.PaymentMethods.CardOnline => " Ödemeniz kartınızla alındı.",
            _ => " Ödemeyi siparişinizi teslim alırken yapacaksınız.",
        });
        if (order.PaymentFee > 0)
            message.Append($" Toplama {StorefrontProductAlertRules.PriceText(order.PaymentFee, order.CurrencyCode)} kapıda ödeme ücreti dahildir.");
        if (order.DiscountTotal > 0)
            message.Append($" {order.CouponCode} kuponuyla {StorefrontProductAlertRules.PriceText(order.DiscountTotal, order.CurrencyCode)} indirim uygulandı.");

        return new StorefrontActionResult(
            "Siparişiniz alındı, teşekkür ederiz!",
            new StorefrontOrderResultCard(
                StorefrontCodes.OrderResultStatuses.Sent,
                number,
                order.GrandTotal,
                order.CurrencyCode,
                paymentName,
                isBankTransfer ? widget.BankTransferInfo : null,
                message.ToString()));
    }

    private static StorefrontActionResult PendingResult(StorefrontWidget? widget, StorefrontOrder order, string paymentName, bool uncertain)
    {
        var message = (uncertain, IsCard(order)) switch
        {
            (true, true) => "Ödemeniz alındı ancak siparişinizin oluştuğu doğrulanamadı. Mağaza kontrol edip sizinle iletişime geçecek; lütfen yeniden ödeme yapmayın.",
            (true, false) => "Siparişiniz mağazaya iletildi ancak sonucu doğrulanamadı. Mağaza kontrol edip sizinle iletişime geçecek; lütfen siparişi tekrar vermeyin.",
            (false, true) => "Ödemeniz alındı, siparişiniz oluşturuluyor; sonucu birazdan bu sohbette görünecek.",
            _ => "Siparişiniz işleniyor; sonucu birkaç saniye içinde bu sohbette görünecek.",
        };
        return new StorefrontActionResult(
            "Siparişiniz işleniyor.",
            new StorefrontOrderResultCard(
                StorefrontCodes.OrderResultStatuses.Pending,
                null,
                order.GrandTotal,
                order.CurrencyCode,
                paymentName,
                order.PaymentMethodCode == StorefrontCodes.PaymentMethods.BankTransfer ? widget?.BankTransferInfo : null,
                message));
    }

    /// <summary>Teslimat adresi ve ödeme yöntemi; eksikse ilgili adımın hatası.</summary>
    private async Task<(StorefrontCustomerAddress Address, StorefrontPaymentMethodOption Payment)> ResolveCheckoutAsync(
        StorefrontWidget widget, StorefrontChatSession session, StorefrontCart cart, StorefrontCustomer customer, CancellationToken cancellationToken)
    {
        var address = cart.ShippingAddressId is { } addressId
            ? await customerService.GetAddressAsync(customer.Id, addressId, cancellationToken)
            : null;
        if (address is null)
            throw StorefrontErrors.CheckoutAddressRequired;

        var options = await paymentMethodService.GetAvailableAsync(widget, session, cart.CurrencyCode, cancellationToken);
        var payment = options.FirstOrDefault(o => o.Code == cart.PaymentMethodCode)
            ?? throw StorefrontErrors.CheckoutPaymentRequired;
        EnsureWithinLimit(cart, payment);

        return (address, payment);
    }

    /// <summary>
    /// Sepet kapıda ödemenin üst limitini aşıyorsa sipariş özeti gösterilmez ve sipariş verilmez. Ürün eklenince ya da stok
    /// kontrolünde fiyat artınca tutar sonradan da aşılabilir.
    /// </summary>
    private static void EnsureWithinLimit(StorefrontCart cart, StorefrontPaymentMethodOption payment)
    {
        if (!StorefrontCashOnDeliveryRules.IsWithinLimit(payment, StorefrontCartService.ToCard(cart).Total))
            throw StorefrontErrors.PaymentLimitExceeded(payment.Name, StorefrontProductAlertRules.PriceText(payment.MaxOrderAmount ?? 0, cart.CurrencyCode));
    }

    /// <summary>
    /// Sepet satırlarını dış sistemden canlı okur: stokta olmayan satır çıkarılır, stoğu aşan adet düşürülür, fiyat
    /// güncellenir. Kaydetmez.
    /// </summary>
    private async Task<StorefrontStockCheck> RefreshAsync(StorefrontWidget widget, StorefrontCart cart, CancellationToken cancellationToken)
    {
        var products = new Dictionary<string, StorefrontCatalogProductModel?>(StringComparer.Ordinal);
        foreach (var productId in cart.Lines.Select(l => l.ExternalProductId).Distinct(StringComparer.Ordinal))
            products[productId] = await ReadLiveAsync(widget, cart, productId, cancellationToken);

        var notes = new List<string>();
        var vatRates = new Dictionary<Guid, decimal>();
        var changed = false;
        var now = DateTime.UtcNow;

        foreach (var line in cart.Lines.OrderBy(l => l.CreatedDate).ToList())
        {
            var product = products.GetValueOrDefault(line.ExternalProductId);
            var variant = product is { IsActive: true }
                ? product.Variants.FirstOrDefault(v => v.ExternalVariantId == line.ExternalVariantId)
                : null;
            var name = line.VariantDescription is null ? line.ProductName : $"{line.ProductName} ({line.VariantDescription})";

            if (variant is null || !variant.IsAvailable)
            {
                notes.Add($"{name} stokta kalmadığı için sepetinizden çıkarıldı.");
                cart.Lines.Remove(line);
                cartLineRepository.Remove(line);
                changed = true;
                continue;
            }

            var lineChanged = false;
            var limit = Math.Min(variant.SellableQuantity, StorefrontCartService.MaxQuantity);
            if (line.Quantity > limit)
            {
                notes.Add($"{name} için stokta {limit} adet kaldı; adet güncellendi.");
                line.Quantity = limit;
                lineChanged = true;
            }

            var price = Math.Round(variant.Price, 2, MidpointRounding.AwayFromZero);
            if (line.UnitPrice != price)
            {
                notes.Add($"{name} fiyatı {line.UnitPrice.ToString("N2", Turkish)} yerine {price.ToString("N2", Turkish)} oldu.");
                line.UnitPrice = price;
                lineChanged = true;
            }

            if (lineChanged)
            {
                line.UpdatedDate = now;
                changed = true;
            }

            vatRates[line.Id] = variant.VatRate;
        }

        if (changed)
            cart.UpdatedDate = now;

        return new StorefrontStockCheck(changed, notes, vatRates, now);
    }

    /// <summary>
    /// Ürünü siteden okur. Site cevap vermezse stok bilinmiyor demektir: ürün tükenmiş sayılmaz, sipariş de verilmez.
    /// </summary>
    private async Task<StorefrontCatalogProductModel?> ReadLiveAsync(StorefrontWidget widget, StorefrontCart cart, string productId, CancellationToken cancellationToken)
    {
        try
        {
            return await productService.GetProductAsync(widget, productId, cancellationToken);
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(ex, "Storefront sipariş öncesi stok kontrolü yapılamadı: CartId={CartId}, ProductId={ProductId}", cart.Id, productId);
            throw StorefrontErrors.StockCheckFailed;
        }
    }

    /// <summary>Stok kontrolünde sepetteki ürünlerin hepsi tükendi: nedeni ve boşalan sepet.</summary>
    internal static StorefrontActionResult SoldOutResult(StorefrontCart cart, StorefrontStockCheck stock)
        => new($"Stok kontrolünde sepetinizde satın alınabilecek ürün kalmadı; sipariş verilmedi. {string.Join(" ", stock.Notes)}",
            StorefrontCartService.ToCard(cart));

    /// <summary>Sohbette verilen kuponun sepetteki (stok kontrolünden sonraki) indirimi; kupon verilmediyse null.</summary>
    private Task<StorefrontCouponDiscount?> GetCouponAsync(
        StorefrontWidget widget, StorefrontChatSession session, StorefrontCart cart, StorefrontCustomer customer, CancellationToken cancellationToken)
        => couponService.GetDiscountAsync(widget, session, cart, customer.Id, StorefrontCartService.ToCard(cart).Total, cancellationToken);

    private StorefrontOrderSummaryCard BuildCard(
        StorefrontChatSession session,
        StorefrontCart cart,
        StorefrontCustomer customer,
        StorefrontCustomerAddress address,
        StorefrontPaymentMethodOption payment,
        StorefrontStockCheck stock,
        StorefrontCouponDiscount? coupon)
    {
        var cartCard = StorefrontCartService.ToCard(cart);
        var mobile = customerService.GetMobile(customer) ?? string.Empty;
        var email = customerService.GetEmail(customer);
        var name = $"{customer.FirstName} {customer.LastName}";
        var paymentFee = StorefrontCashOnDeliveryRules.GetFee(payment, cartCard.Total);
        var discount = coupon?.Amount ?? 0m;
        var grandTotal = cartCard.Total - discount + ShippingTotal + paymentFee;

        // Telefonu doğrulanmamış ziyaretçiye siteden gelen bilgi açık yazılmaz; sohbette kendi yazdığı bilgi açıktır.
        var isVerified = phoneVerification.IsVerified(session, mobile);
        var hideCustomer = session.IsCustomerRecognized && !isVerified;
        var hideAddress = cart.IsSavedAddress && !isVerified;

        var notice = payment.Code switch
        {
            StorefrontCodes.PaymentMethods.CardOnline => "Onayladığınızda PayTR'nin güvenli ödeme formu açılır; ödemeniz alınınca siparişiniz oluşturulur.",
            StorefrontCodes.PaymentMethods.BankTransfer => "Havale / EFT bilgileri sipariş onaylandıktan sonra gösterilecek.",
            // Toplam kartın üstünde kalır; ücret onay düğmesinin yanında da görülsün.
            _ when paymentFee > 0 => $"Siparişinizi teslim alırken {StorefrontProductAlertRules.PriceText(grandTotal, cart.CurrencyCode)} ödeyeceksiniz ({StorefrontProductAlertRules.PriceText(paymentFee, cart.CurrencyCode)} kapıda ödeme ücreti dahil).",
            _ => "Ödemeyi siparişinizi teslim alırken yapacaksınız.",
        };

        return new StorefrontOrderSummaryCard(
            cartCard.Lines,
            cartCard.ItemCount,
            cartCard.Total,
            paymentFee > 0 ? paymentFee : null,
            grandTotal,
            cart.CurrencyCode,
            hideCustomer ? StorefrontMaskRules.Name(name) : name,
            StorefrontContactRules.FormatMobile(mobile),
            hideCustomer && email is not null ? StorefrontMaskRules.Email(email) : email,
            hideAddress ? StorefrontMaskRules.Address(address) : FormatAddress(address),
            payment.Code,
            payment.Name,
            notice,
            stock.CheckedDate,
            stock.Notes,
            ComputeKey(cart, customer, mobile, email, address, payment, paymentFee, coupon),
            discount > 0 ? discount : null,
            coupon?.Code,
            coupon?.Note);
    }

    /// <summary>
    /// Özetin anahtarı: sepet, satırlar (varyant, adet, fiyat), müşteri, adres, ödeme yöntemi, kapıda ödeme ücreti ve kupon indiriminden üretilir. Özetteki
    /// herhangi bir bilgi değişirse anahtar da değişir; eski özetle onay verilemez. Sipariş kaydında tekrar
    /// gönderimi önleyen anahtar olarak da kullanılır.
    /// </summary>
    private static string ComputeKey(StorefrontCart cart, StorefrontCustomer customer, string mobile, string? email, StorefrontCustomerAddress address, StorefrontPaymentMethodOption payment, decimal paymentFee,
        StorefrontCouponDiscount? coupon)
    {
        var builder = new StringBuilder();
        builder.Append(cart.Id.ToString("N")).Append('|');
        foreach (var line in cart.Lines.OrderBy(l => l.ExternalVariantId, StringComparer.Ordinal))
        {
            builder.Append(line.ExternalVariantId).Append(':')
                .Append(line.Quantity.ToString(CultureInfo.InvariantCulture)).Append(':')
                .Append(line.UnitPrice.ToString("0.00", CultureInfo.InvariantCulture)).Append(';');
        }

        builder.Append('|').Append(customer.Id.ToString("N"))
            .Append('|').Append(customer.FirstName).Append('|').Append(customer.LastName)
            .Append('|').Append(mobile).Append('|').Append(email)
            .Append('|').Append(address.Id.ToString("N")).Append('|').Append(address.AddressHash)
            .Append('|').Append(payment.Code);
        if (paymentFee > 0)
            builder.Append('|').Append(paymentFee.ToString("0.00", CultureInfo.InvariantCulture));
        if (coupon is { Amount: > 0 })
            builder.Append("|coupon:").Append(coupon.Code).Append(':').Append(coupon.Amount.ToString("0.00", CultureInfo.InvariantCulture));

        return StorefrontContactRules.Hash(builder.ToString());
    }

    private static string FormatAddress(StorefrontCustomerAddress address)
    {
        var phone = address.RecipientPhone is null ? null : $" ({StorefrontContactRules.FormatMobile(address.RecipientPhone)})";
        var zip = string.IsNullOrWhiteSpace(address.ZipCode) ? string.Empty : $" {address.ZipCode}";
        return $"{address.RecipientFirstName} {address.RecipientLastName}{phone} — {StorefrontAddressText.FullLine(address)}, {address.DistrictName} / {address.CityName}{zip}";
    }

    private static string FormatPaymentAddress(StorefrontCustomerAddress address)
        => $"{StorefrontAddressText.FullLine(address)}, {address.DistrictName} / {address.CityName}";

    private static void CloseCart(StorefrontCart cart, DateTime now)
    {
        cart.StatusCode = StorefrontCodes.CartStatuses.Ordered;
        cart.UpdatedDate = now;
    }

    /// <summary>Yazılamayan yeni siparişi bağlamdan çıkarır (sonraki SaveChanges aynı hatayı tekrarlamasın).</summary>
    private void Detach(StorefrontOrder order)
    {
        foreach (var line in order.Lines.ToList())
            orderLineRepository.Remove(line);
        orderRepository.Remove(order);
    }

    private static string? Truncate(string? value, int maxLength)
        => string.IsNullOrEmpty(value) ? value : value.Length <= maxLength ? value : value[..maxLength];
}
