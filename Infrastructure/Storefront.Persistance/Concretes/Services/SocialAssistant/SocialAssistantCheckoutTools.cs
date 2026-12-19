using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.Services;
using Domain.Exceptions;
using Storefront.Application.DTOs.Chat;
using Storefront.Application.Repositories;
using Storefront.Application.Services;
using Storefront.Domain.Constants;
using Storefront.Persistance.Concretes.Services.Chat;
using Storefront.Persistance.Concretes.Services.Checkout;
using Storefront.Persistance.Concretes.Services.Common;
using Storefront.Persistance.Concretes.Services.ProductAlert;

namespace Storefront.Persistance.Concretes.Services.SocialAssistant;

/// <summary>
/// Sohbetten sipariş (Ayarlar → Sipariş İşlemleri → "Sohbetten sipariş al"). Sepet ve sipariş Web Sitesi AI Asistanı'nın servisleriyle
/// alınır (aynı kurallar: stok kontrolü, telefonun SMS koduyla doğrulanması, il / ilçe / mahalle listesi, ödeme yöntemleri, kapıda
/// ödeme sınırı, kupon, kargo ücreti, havale takibi); sitedeki formların bilgisi müşteriden mesajla istenir. Havale ve kapıda ödemede
/// sipariş siteye yazılır: özeti ve onay düğmelerini sunucu gönderir, sipariş yalnız müşteri o özeti sonraki mesajında onaylayınca
/// verilir. Kartla ödeme sitede yapılır: Shopify'da ürünleri sepette hazır bağlantı, öteki sitelerde ürünlerin kartları gönderilir.
/// </summary>
internal sealed class SocialAssistantCheckoutTools(
    IStorefrontCartService cartService,
    IStorefrontCheckoutService checkoutService,
    IStorefrontGeographyService geographyService,
    IStorefrontReferenceRepository referenceRepository,
    StorefrontOrderGatewayResolver gatewayResolver,
    SocialAssistantOrderSessions orderSessions) : ISocialAssistantTools
{
    private const string AddToCartTool = "add_to_cart";
    private const string ViewCartTool = "view_cart";
    private const string UpdateCartTool = "update_cart_item";
    private const string StartCheckoutTool = "start_checkout";
    private const string SelectPaymentTool = "select_payment";
    private const string SaveCustomerTool = "save_customer";
    private const string UseSavedCustomerTool = "use_saved_customer";
    private const string VerifyCodeTool = "verify_checkout_code";
    private const string ResendCodeTool = "resend_checkout_code";
    private const string AddressOptionsTool = "find_address_options";
    private const string SaveAddressTool = "save_address";
    private const string UseSavedAddressTool = "use_saved_address";
    private const string ConfirmOrderTool = "confirm_order";
    private const string CheckoutLinkTool = "get_checkout_link";

    private const string ConfirmPayload = "ORDER_CONFIRM";
    private const string EditPayload = "ORDER_EDIT";
    private const string ConfirmTitle = "Onaylıyorum";
    private const string EditTitle = "Düzelt";
    private const int MaxAddressOptions = 40;

    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");
    private static readonly StorefrontClientContext Client = new(null, null, null);

    /// <inheritdoc />
    public async Task PrepareAsync(SocialAssistantTurn turn, CancellationToken cancellationToken)
    {
        if (!turn.HasProducts || !turn.Setting.IsOrderEnabled || !turn.Widget.IsOrderEnabled || turn.Request.StorefrontWidgetId is null
            || await gatewayResolver.FindForOrderingAsync(turn.Widget, cancellationToken) is null)
            return;

        turn.HasCheckout = true;
        turn.MayAskContact = true;
        await orderSessions.AttachAsync(turn, cancellationToken);
    }

    /// <inheritdoc />
    public void AppendRules(StringBuilder builder, SocialAssistantTurn turn)
    {
        if (!turn.HasCheckout)
            return;

        builder.AppendLine();
        builder.AppendLine("SİPARİŞ");
        builder.AppendLine($"- Müşteri bir ürünü almak isterse beden / rengi belli değilse sor ({StorefrontProductToolkit.GetProductDetailsTool} ile stoktakileri al), sonra {AddToCartTool} ile sepete ekle. Sepeti sorarsa {ViewCartTool}, adedi değiştirmek ya da çıkarmak isterse {UpdateCartTool}. Sepete eklemeden \"ekledim\" deme.");
        builder.AppendLine($"- Müşteri siparişi tamamlamak isterse {StartCheckoutTool} kullan. Her aracın çıktısındaki step sıradaki adımdır, todo ne yapacağındır: o adımın bilgisini mesajla iste (bir mesajda en fazla iki soru), müşteri yazınca adımın aracını kullan. Adımları atlama, müşterinin yazmadığı bilgiyi uydurma.");
        builder.AppendLine($"- Ödeme: seçenekleri adlarıyla söyle. Havale / EFT ya da kapıda ödemeyi seçerse {SelectPaymentTool}. Kartla ödemek isterse kart bilgisi isteme: {CheckoutLinkTool} ile sitedeki ödeme bağlantısını gönder, siparişi sitede tamamlayacağını söyle.");
        builder.AppendLine($"- Müşteri bilgisi: ad, soyad, cep telefonu ve e-posta gerekir ({SaveCustomerTool}). Telefonuna 6 haneli kod gider; müşteri kodu yazınca {VerifyCodeTool}. Kod gelmediyse {ResendCodeTool}. Kodu tahmin etme, başka yoldan isteme.");
        builder.AppendLine($"- Adres: il, ilçe, mahalle ve açık adres (sokak, bina / daire no) gerekir; alıcı başkasıysa adını ve telefonunu da iste. İlçe ya da mahalle adından emin değilsen {AddressOptionsTool} ile listeden bul; listede olmayan adı yazma. Hepsi belli olunca {SaveAddressTool}.");
        builder.AppendLine($"- Sipariş özetini (ürünler, tutarlar, adres, ödeme) ve \"{ConfirmTitle}\" / \"{EditTitle}\" düğmelerini sistem ayrıca gönderir: özeti, tutarları ve banka bilgisini sen yazma, kısa bir cümleyle kontrol edip onaylamasını iste.");
        builder.AppendLine($"- Siparişi yalnız müşteri özeti gördükten sonraki mesajında açıkça onaylarsa (\"{ConfirmTitle}\", \"onaylıyorum\", \"tamam ver\") {ConfirmOrderTool} ile ver. \"{EditTitle}\" derse neyi değiştirmek istediğini sor ve ilgili aracı yeniden kullan; yeni özet gönderilir. Siparişin sonucunu (sipariş numarası, havale bilgisi) da sistem gönderir; sen kısa bir teşekkür yaz.");
        builder.AppendLine("- Araç error dönerse nedenini müşteriye kendi cümlenle söyle ve düzeltmesini iste; sipariş verilemiyorsa ürünün sitedeki bağlantısını öner.");
        if (turn.HasStoredSession && turn.State.OrderSummaryKey is not null)
            builder.AppendLine($"- Bu müşteriye sipariş özeti gönderildi ve onayı bekleniyor. Müşteri onaylarsa {ConfirmOrderTool}; vazgeçerse ya da değiştirmek isterse ilgili aracı kullan.");
    }

    /// <inheritdoc />
    public IEnumerable<OpenAiTool> BuildTools(SocialAssistantTurn turn)
        => turn.HasCheckout
            ?
            [
                AddToCartDefinition, ViewCartDefinition, UpdateCartDefinition, StartCheckoutDefinition, SelectPaymentDefinition,
                SaveCustomerDefinition, UseSavedCustomerDefinition, VerifyCodeDefinition, ResendCodeDefinition, AddressOptionsDefinition,
                SaveAddressDefinition, UseSavedAddressDefinition, ConfirmOrderDefinition, CheckoutLinkDefinition,
            ]
            : [];

    /// <inheritdoc />
    public async Task<string?> TryExecuteAsync(string name, JsonElement args, SocialAssistantTurn turn, CancellationToken cancellationToken)
    {
        if (!turn.HasCheckout)
            return null;

        try
        {
            return name switch
            {
                AddToCartTool => await AddToCartAsync(args, turn, cancellationToken),
                ViewCartTool => DescribeCart(await cartService.GetCartAsync(turn.Session, cancellationToken)),
                UpdateCartTool => await UpdateCartAsync(args, turn, cancellationToken),
                StartCheckoutTool => await RunAsync(StorefrontCodes.ChatActions.StartCheckout, Request(), turn, cancellationToken),
                SelectPaymentTool => await SelectPaymentAsync(StorefrontToolJson.GetString(args, "code"), turn, cancellationToken),
                SaveCustomerTool => await RunAsync(StorefrontCodes.ChatActions.SaveCustomer, Request() with
                {
                    Customer = new StorefrontCheckoutCustomerInput(
                        StorefrontToolJson.GetString(args, "first_name"),
                        StorefrontToolJson.GetString(args, "last_name"),
                        StorefrontToolJson.GetString(args, "phone"),
                        StorefrontToolJson.GetString(args, "email")),
                }, turn, cancellationToken),
                UseSavedCustomerTool => await RunAsync(StorefrontCodes.ChatActions.UseSavedCustomer, Request(), turn, cancellationToken),
                VerifyCodeTool => await RunAsync(StorefrontCodes.ChatActions.VerifyPhone, Request() with
                {
                    Code = StorefrontToolJson.GetString(args, "code"),
                }, turn, cancellationToken),
                ResendCodeTool => await RunAsync(StorefrontCodes.ChatActions.ResendCode, Request(), turn, cancellationToken),
                AddressOptionsTool => await FindAddressOptionsAsync(args, cancellationToken),
                SaveAddressTool => await RunAsync(StorefrontCodes.ChatActions.SaveAddress, Request() with
                {
                    Address = new StorefrontCheckoutAddressInput(
                        StorefrontToolJson.GetString(args, "recipient_first_name"),
                        StorefrontToolJson.GetString(args, "recipient_last_name"),
                        StorefrontToolJson.GetString(args, "recipient_phone"),
                        StorefrontToolJson.GetString(args, "city"),
                        StorefrontToolJson.GetString(args, "district"),
                        StorefrontToolJson.GetString(args, "address"),
                        StorefrontToolJson.GetString(args, "zip_code"),
                        StorefrontToolJson.GetString(args, "quarter")),
                }, turn, cancellationToken),
                UseSavedAddressTool => await RunAsync(StorefrontCodes.ChatActions.UseSavedAddress, Request() with
                {
                    SavedAddressId = StorefrontToolJson.GetString(args, "address_id"),
                }, turn, cancellationToken),
                ConfirmOrderTool => await ConfirmAsync(StorefrontToolJson.GetString(args, "note"), turn, cancellationToken),
                CheckoutLinkTool => await CheckoutLinkAsync(turn, cancellationToken),
                _ => null,
            };
        }
        catch (AppException ex)
        {
            return StorefrontToolJson.Serialize(new { error = ex.Message });
        }
    }

    private static StorefrontChatActionRequest Request() => new(string.Empty, string.Empty, string.Empty);

    private async Task<string> AddToCartAsync(JsonElement args, SocialAssistantTurn turn, CancellationToken cancellationToken)
    {
        var productId = StorefrontToolJson.GetString(args, "product_id");
        if (string.IsNullOrWhiteSpace(productId))
            return StorefrontToolJson.Serialize(new { error = "product_id boş olamaz." });
        var quantity = args.TryGetProperty("quantity", out var q) && q.TryGetInt32(out var value) ? value : 1;

        // Sepet ve sipariş kayıtlı oturuma bağlıdır; konuşmanın ilk ürününde açılır.
        await orderSessions.EnsureAsync(turn, cancellationToken);
        var added = await cartService.AddAsync(
            turn.Widget, turn.Session, productId.Trim(), StorefrontToolJson.GetString(args, "variant_id")?.Trim(), quantity, cancellationToken);
        return StorefrontToolJson.Serialize(new
        {
            added = new
            {
                line_id = added.LineId,
                name = added.ProductName,
                variant = added.VariantLabel,
                quantity = added.Quantity,
                unit_price = Price(added.UnitPrice, added.CurrencyCode),
            },
            cart = new { item_count = added.CartItemCount, total = Price(added.CartTotal, added.CurrencyCode) },
            todo = $"Sepete eklendiğini söyle; başka bir şey isteyip istemediğini ya da siparişi tamamlamak isteyip istemediğini sor (tamamlamak isterse {StartCheckoutTool}).",
        });
    }

    private async Task<string> UpdateCartAsync(JsonElement args, SocialAssistantTurn turn, CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(StorefrontToolJson.GetString(args, "line_id"), out var lineId))
            return StorefrontToolJson.Serialize(new { error = $"line_id geçersiz; {ViewCartTool} ile sepetteki satırı al." });
        var quantity = args.TryGetProperty("quantity", out var q) && q.TryGetInt32(out var value) ? value : -1;
        return DescribeCart(await cartService.UpdateQuantityAsync(turn.Widget, turn.Session, lineId, quantity, cancellationToken));
    }

    /// <summary>Kartla ödeme sitede yapılır; sitedeki asistanın kartı (ürünleri sitenin sepetine ekleyen pencere) burada yoktur.</summary>
    private async Task<string> SelectPaymentAsync(string? code, SocialAssistantTurn turn, CancellationToken cancellationToken)
        => StorefrontPaymentRules.IsSiteCheckout(code?.Trim().ToLowerInvariant())
            ? await CheckoutLinkAsync(turn, cancellationToken)
            : await RunAsync(StorefrontCodes.ChatActions.SelectPayment, Request() with { PaymentMethodCode = code }, turn, cancellationToken);

    /// <summary>Sitedeki sohbetin kart düğmesiyle aynı işlem; dönen kart (sıradaki adım) asistana veri olarak anlatılır.</summary>
    private async Task<string> RunAsync(string action, StorefrontChatActionRequest request, SocialAssistantTurn turn, CancellationToken cancellationToken)
    {
        if (!turn.HasStoredSession)
            return StorefrontToolJson.Serialize(new { error = $"Sepet boş. Önce ürünü {AddToCartTool} ile sepete ekle." });

        await orderSessions.SyncCouponAsync(turn, cancellationToken);
        var result = await checkoutService.HandleAsync(action, turn.Widget, turn.Session, request with { Action = action }, Client, cancellationToken);
        return Describe(result, turn);
    }

    /// <summary>
    /// Sipariş yalnız müşteriye gönderilen özetin anahtarıyla, özetten sonra gelen bir müşteri mesajında verilir: model özeti aynı
    /// cevapta onaylayamaz, eski özetle sipariş veremez (özet değiştiyse yenisi gönderilir).
    /// </summary>
    private async Task<string> ConfirmAsync(string? note, SocialAssistantTurn turn, CancellationToken cancellationToken)
    {
        var (key, sentDate) = (turn.State.OrderSummaryKey, turn.State.OrderSummaryDate);
        if (!turn.HasStoredSession || key is null || sentDate is null)
            return StorefrontToolJson.Serialize(new { error = $"Müşteriye henüz sipariş özeti gönderilmedi. Önce {StartCheckoutTool} ile adımları tamamla." });
        if (!turn.Request.Thread.Messages.Any(m => m.Role == SocialMessageRole.Customer && m.SentDate > sentDate))
            return StorefrontToolJson.Serialize(new { error = "Müşteri özeti henüz görmedi; onayını bekle." });

        return await RunAsync(StorefrontCodes.ChatActions.ConfirmOrder, Request() with { ConfirmationKey = key, Note = note }, turn, cancellationToken);
    }

    private string Describe(StorefrontActionResult result, SocialAssistantTurn turn)
    {
        object data = result.Card switch
        {
            StorefrontPaymentOptionsCard payments => new
            {
                step = "payment",
                options = payments.Options.Select(o => new
                {
                    code = o.Code,
                    name = o.Name,
                    pays_on_site = StorefrontPaymentRules.IsSiteCheckout(o.Code),
                    // Banka bilgisi sipariş onaylanınca gönderilir; seçimde yalnız kapıda ödeme ücreti gibi notlar gerekir.
                    note = o.Code == StorefrontCodes.PaymentMethods.BankTransfer || StorefrontPaymentRules.IsSiteCheckout(o.Code) ? null : o.Description,
                }),
                notice = payments.Notice,
                todo = $"Ödemeyi nasıl yapmak istediğini sor. Havale / kapıda ödemede {SelectPaymentTool}; pays_on_site (kartla) seçerse {CheckoutLinkTool}.",
            },
            StorefrontCustomerFormCard customer when customer.Saved is { } saved => new
            {
                step = "saved_customer",
                saved = new { name = saved.Name, phone = saved.Phone, email = saved.Email },
                todo = $"Sitede kayıtlı bu bilgilerle devam edilsin mi diye sor. Evet derse {UseSavedCustomerTool}; başka bilgi verirse {SaveCustomerTool}.",
            },
            StorefrontCustomerFormCard customer => new
            {
                step = "customer",
                known = new { first_name = customer.FirstName, last_name = customer.LastName, phone = customer.Phone, email = customer.Email },
                todo = $"Ad, soyad, cep telefonu ve e-postasını iste (known'da olanı yeniden sorma, doğru mu diye teyit et). Hepsi belli olunca {SaveCustomerTool}; telefonuna doğrulama kodu gidecek.",
            },
            StorefrontPhoneVerificationCard verification => new
            {
                step = "verify_phone",
                masked_phone = verification.MaskedPhone,
                can_resend = verification.CanResend,
                todo = $"{verification.MaskedPhone} numarasına gönderilen 6 haneli kodu yazmasını iste; yazınca {VerifyCodeTool}.",
            },
            StorefrontSavedAddressesCard addresses => new
            {
                step = "saved_address",
                options = addresses.Options.Select(o => new { address_id = o.Id, title = o.Title, description = o.Description }),
                todo = $"Sitede kayıtlı adreslerini sırala ve hangisine gönderileceğini sor. Birini seçerse {UseSavedAddressTool}; yeni adres verirse {SaveAddressTool}.",
            },
            StorefrontAddressFormCard address => new
            {
                step = "address",
                known = new
                {
                    recipient_first_name = address.RecipientFirstName,
                    recipient_last_name = address.RecipientLastName,
                    recipient_phone = address.Phone,
                    city = address.City,
                    district = address.District,
                    quarter = address.Quarter,
                    address = address.Address,
                },
                todo = $"Teslimat adresini iste: il, ilçe, mahalle ve açık adres. Alıcı müşterinin kendisi değilse adını ve telefonunu da iste. Hepsi belli olunca {SaveAddressTool}.",
            },
            StorefrontOrderSummaryCard summary => SendSummary(summary, turn),
            StorefrontOrderResultCard order => SendResult(order, turn),
            StorefrontCartCard cart => new
            {
                step = "cart",
                cart = CartData(cart),
                changes = cart.Changes,
                todo = cart.Lines.Count == 0
                    ? "Sepetteki ürünler tükendi; müşteriye söyle ve benzer ürün öner."
                    : $"Stok kontrolünde sepet değişti (changes): müşteriye söyle, devam etmek isterse {StartCheckoutTool}.",
            },
            _ => new { step = "info" },
        };

        return StorefrontToolJson.Serialize(new { message = result.Text, data, note = "message sitedeki sohbet penceresi içindir (form, düğme der); müşteriye kendi cümlenle, mesajla yaz." });
    }

    /// <summary>Özet ve onay düğmeleri cevaptan sonra gider; anahtar yazışmanın durumuna yazılır (onay yalnız onunla verilir).</summary>
    private object SendSummary(StorefrontOrderSummaryCard summary, SocialAssistantTurn turn)
    {
        turn.State.OrderSummaryKey = summary.ConfirmationKey;
        turn.State.OrderSummaryDate = DateTime.UtcNow;
        turn.FollowUp = new SocialFollowUp(
            SummaryText(summary, turn.Request.Channel.MaxTextLength),
            [new SocialQuickReply(ConfirmTitle, ConfirmPayload), new SocialQuickReply(EditTitle, EditPayload)]);
        return new
        {
            step = "summary",
            sent_to_customer = true,
            changes = summary.Changes,
            coupon_note = summary.CouponNote,
            todo = $"Özet ve düğmeler müşteriye ayrıca gönderiliyor; özeti yazma. Kısa bir cümleyle kontrol edip onaylamasını iste. Onaylarsa (sonraki mesajında) {ConfirmOrderTool}.",
        };
    }

    /// <summary>Siparişin sonucu (numara, havale bilgisi) cevaptan sonra gider; özet kullanıldı, yeniden onaylanamaz.</summary>
    private static object SendResult(StorefrontOrderResultCard order, SocialAssistantTurn turn)
    {
        var placed = order.Status != StorefrontCodes.OrderResultStatuses.Failed;
        if (placed)
        {
            turn.State.OrderSummaryKey = null;
            turn.State.OrderSummaryDate = null;
        }

        var text = string.IsNullOrWhiteSpace(order.BankTransferInfo) ? order.Message : $"{order.Message}\n\n{order.BankTransferInfo.Trim()}";
        turn.FollowUp = new SocialFollowUp(Fit(text, turn.Request.Channel.MaxTextLength), []);
        return new
        {
            step = "result",
            status = order.Status,
            order_number = order.OrderNumber,
            sent_to_customer = true,
            todo = placed
                ? "Siparişin sonucu ve (havalede) banka bilgisi müşteriye ayrıca gönderiliyor; numarayı ve banka bilgisini yeniden yazma. Kısa bir teşekkür yaz."
                : "Sipariş oluşturulamadı; sonuç müşteriye ayrıca gönderiliyor. Biraz sonra yeniden deneyebileceğini ya da ürünü sitede alabileceğini söyle.",
        };
    }

    /// <summary>Kanalın düz metni; uzun sepette ürünler kısaltılır ki tutar ve adres kesilmesin.</summary>
    private static string SummaryText(StorefrontOrderSummaryCard summary, int maxLength)
    {
        var currency = summary.CurrencyCode;
        var products = summary.Lines
            .Select(l => $"{l.Quantity} x {(string.IsNullOrWhiteSpace(l.VariantLabel) ? l.ProductName : $"{l.ProductName} ({l.VariantLabel})")}: {Price(l.LineTotal, currency)}")
            .ToList();

        var totals = new List<string> { $"Ürünler: {Price(summary.ProductTotal, currency)}" };
        if (summary.DiscountTotal is > 0)
            totals.Add($"İndirim ({summary.CouponCode}): -{Price(summary.DiscountTotal.Value, currency)}");
        if (summary.ShippingFee is { } shipping)
            totals.Add(shipping > 0 ? $"Kargo: {Price(shipping, currency)}" : "Kargo: Ücretsiz");
        if (summary.PaymentFee is > 0)
            totals.Add($"Kapıda ödeme ücreti: {Price(summary.PaymentFee.Value, currency)}");
        totals.Add($"Toplam: {Price(summary.GrandTotal, currency)}");

        var details = new List<string>
        {
            $"Alıcı: {summary.CustomerName}, {summary.Phone}",
            $"Adres: {summary.ShippingAddress}",
            $"Ödeme: {summary.PaymentMethodName}",
        };
        if (!string.IsNullOrWhiteSpace(summary.Email))
            details.Insert(1, $"E-posta: {summary.Email}");
        var notes = new[] { summary.Changes is { Count: > 0 } changes ? "Değişenler: " + string.Join(" ", changes) : null, summary.CouponNote, summary.Notice }
            .Where(n => !string.IsNullOrWhiteSpace(n))
            .ToList();
        var footer = $"Bilgiler doğruysa \"{ConfirmTitle}\"a, değiştirmek istediğiniz bir şey varsa \"{EditTitle}\"e dokunun.";

        string Compose(IReadOnlyList<string> lines) => string.Join("\n", new[]
        {
            "Sipariş özetiniz",
            string.Join("\n", lines),
            string.Join("\n", totals),
            string.Join("\n", details),
            notes.Count > 0 ? string.Join("\n", notes) : null,
            footer,
        }.Where(p => !string.IsNullOrEmpty(p)).Select((p, i) => i <= 1 ? p : "\n" + p));

        // Sığmazsa ürün satırları azaltılır ("ve 3 ürün daha"); yine sığmazsa metin kesilir.
        for (var shown = products.Count; shown >= 1; shown--)
        {
            IReadOnlyList<string> lines = shown == products.Count ? products : [.. products.Take(shown), $"ve {products.Count - shown} ürün daha"];
            var text = Compose(lines);
            if (text.Length <= maxLength)
                return text;
        }
        return Fit(Compose(products.Take(1).ToList()), maxLength);
    }

    /// <summary>
    /// Kartla ödeme: Shopify'da ürünleri sepette hazır, sitenin ödeme sayfasını açan bağlantı (kupon varsa indirimi uygulanmış); öteki
    /// sitelerde sepet bağlantısı yoktur, ürünlerin kartları gider ve müşteri ürünü sitede sepete ekler.
    /// </summary>
    private async Task<string> CheckoutLinkAsync(SocialAssistantTurn turn, CancellationToken cancellationToken)
    {
        if (!turn.HasStoredSession)
            return StorefrontToolJson.Serialize(new { error = $"Sepet boş. Önce ürünü {AddToCartTool} ile sepete ekle." });

        var cart = await cartService.GetCartAsync(turn.Session, cancellationToken);
        var siteLines = await cartService.GetSiteLinesAsync(turn.Session, cancellationToken);
        if (cart.Lines.Count == 0 || siteLines.Count == 0)
            return StorefrontToolJson.Serialize(new { error = $"Sepet boş. Önce ürünü {AddToCartTool} ile sepete ekle." });

        var domain = StorefrontDomainRules.Split(turn.Widget.AllowedDomains).FirstOrDefault();
        var platform = await referenceRepository.GetExtensionCodeAsync(turn.Widget.CompanyExtensionId, cancellationToken);
        var variants = siteLines.Select(l => (Id: ShopifyVariantNumber(l.VariantId), l.Quantity)).ToList();
        if (platform == StorefrontCodes.SourceProviders.Shopify && domain is not null && variants.All(v => v.Id is not null))
        {
            var url = $"https://{domain}/cart/{string.Join(",", variants.Select(v => $"{v.Id}:{v.Quantity}"))}";
            if (turn.State.CouponCode is { Length: > 0 } coupon)
                url += $"?discount={Uri.EscapeDataString(coupon)}";
            turn.Cards.Add(new SocialProductCard(
                "Sepetiniz hazır",
                $"{cart.ItemCount} ürün · {Price(cart.Total, cart.CurrencyCode)}",
                cart.Lines.FirstOrDefault(l => !string.IsNullOrWhiteSpace(l.ImageUrl))?.ImageUrl,
                SocialAssistantSalesTracking.Tag(url, turn)));
            return StorefrontToolJson.Serialize(new
            {
                kind = "cart_link",
                todo = "Ürünlerinin sitedeki sepetinde hazır olduğu bağlantı kartla gönderiliyor (bağlantıyı yazma): karta dokununca ödeme sayfası açılır, kartla ödemeyi orada yapar"
                    + (turn.State.CouponCode is null ? "." : "; kuponu da uygulanmış olur."),
            });
        }

        foreach (var line in cart.Lines.Where(l => !string.IsNullOrWhiteSpace(l.ProductUrl)).Take(turn.Request.Channel.MaxCards))
        {
            turn.Cards.Add(new SocialProductCard(
                string.IsNullOrWhiteSpace(line.VariantLabel) ? line.ProductName : $"{line.ProductName} ({line.VariantLabel})",
                $"{line.Quantity} adet · {Price(line.LineTotal, cart.CurrencyCode)}",
                line.ImageUrl,
                SocialAssistantSalesTracking.Tag(line.ProductUrl, turn)));
        }
        return StorefrontToolJson.Serialize(new
        {
            kind = "product_links",
            todo = "Bu sitede hazır sepet bağlantısı yok: sepetteki ürünlerin kartları gönderiliyor. Karttaki \"Sitede aç\"tan ürünü (aynı beden / renkle) sitede sepete ekleyip kartla ödeyebileceğini söyle"
                + (turn.State.CouponCode is { } code ? $"; {code} kuponunu ödeme adımında girebilir." : "."),
        });
    }

    /// <summary>Sepetteki varyant Shopify'ın sayısal kimliğidir (gid://shopify/ProductVariant/123 de olabilir); sayı değilse null.</summary>
    private static string? ShopifyVariantNumber(string? variantId)
    {
        var id = variantId?.Trim() ?? string.Empty;
        id = id[(id.LastIndexOf('/') + 1)..];
        return id.Length > 0 && id.All(char.IsAsciiDigit) ? id : null;
    }

    private async Task<string> FindAddressOptionsAsync(JsonElement args, CancellationToken cancellationToken)
    {
        var city = StorefrontToolJson.GetString(args, "city");
        if (string.IsNullOrWhiteSpace(city))
            return StorefrontToolJson.Serialize(new { error = "city boş olamaz." });

        var district = StorefrontToolJson.GetString(args, "district");
        var options = await geographyService.GetOptionsAsync(city.Trim(), string.IsNullOrWhiteSpace(district) ? null : district.Trim(), cancellationToken);
        var query = StorefrontToolJson.GetString(args, "query")?.Trim();
        var matches = string.IsNullOrEmpty(query)
            ? options
            : options.Where(o => o.Name.Contains(query, StringComparison.CurrentCultureIgnoreCase)
                || Turkish.CompareInfo.IndexOf(o.Name, query, CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0).ToList();
        return StorefrontToolJson.Serialize(new
        {
            kind = district is null ? "districts" : "quarters",
            total = matches.Count,
            options = matches.Take(MaxAddressOptions).Select(o => o.Name),
            note = options.Count == 0
                ? "Bu il / ilçe listede bulunamadı; adını müşteriye teyit ettir."
                : matches.Count > MaxAddressOptions ? "Liste uzun; query ile daralt." : null,
        });
    }

    private static string DescribeCart(StorefrontCartCard cart) => StorefrontToolJson.Serialize(new
    {
        cart = CartData(cart),
        todo = cart.Lines.Count == 0 ? "Sepet boş." : $"Siparişi tamamlamak isterse {StartCheckoutTool}.",
    });

    private static object CartData(StorefrontCartCard cart) => new
    {
        lines = cart.Lines.Select(l => new
        {
            line_id = l.LineId,
            name = l.ProductName,
            variant = l.VariantLabel,
            quantity = l.Quantity,
            line_total = Price(l.LineTotal, cart.CurrencyCode),
        }),
        item_count = cart.ItemCount,
        total = Price(cart.Total, cart.CurrencyCode),
    };

    private static string Price(decimal amount, string currencyCode) => StorefrontProductAlertRules.PriceText(amount, currencyCode);

    private static string Fit(string text, int maxLength) => text.Length <= maxLength ? text : text[..(maxLength - 1)].TrimEnd() + "…";

    private static OpenAiTool Tool(string name, string description, Dictionary<string, OpenAiPropertyDefinition>? properties = null, List<string>? required = null) => new()
    {
        Name = name,
        Description = description,
        Parameters = new OpenAiFunctionParameters
        {
            Properties = properties ?? new Dictionary<string, OpenAiPropertyDefinition>(),
            Required = required,
        },
    };

    private static OpenAiPropertyDefinition Text(string description) => new() { Type = "string", Description = description };

    private static readonly OpenAiTool AddToCartDefinition = Tool(AddToCartTool,
        "Ürünü sepete ekler (stok canlı kontrol edilir). Birden çok beden / rengi olan üründe variant_id gerekir.",
        new()
        {
            ["product_id"] = Text("search_products / get_product_details sonucundaki product_id."),
            ["variant_id"] = Text("get_product_details sonucundaki, müşterinin seçtiği beden / rengin variant_id'si."),
            ["quantity"] = new() { Type = "integer", Description = "Adet (verilmezse 1)." },
        },
        ["product_id"]);

    private static readonly OpenAiTool ViewCartDefinition = Tool(ViewCartTool, "Sepetteki ürünleri (line_id, adet, tutar) ve toplamı döner.");

    private static readonly OpenAiTool UpdateCartDefinition = Tool(UpdateCartTool,
        "Sepetteki bir satırın adedini değiştirir; 0 verilirse ürünü sepetten çıkarır.",
        new()
        {
            ["line_id"] = Text("view_cart sonucundaki line_id."),
            ["quantity"] = new() { Type = "integer", Description = "Yeni adet (0: çıkar)." },
        },
        ["line_id", "quantity"]);

    private static readonly OpenAiTool StartCheckoutDefinition = Tool(StartCheckoutTool,
        "Siparişi başlatır: stok kontrol edilir ve sıradaki adım (ödeme, müşteri bilgisi, telefon kodu, adres ya da özet) döner.");

    private static readonly OpenAiTool SelectPaymentDefinition = Tool(SelectPaymentTool,
        "Ödeme yöntemini seçer (payment adımındaki code). Kartla ödemede siteye bağlantı döner.",
        new() { ["code"] = Text("payment adımındaki seçeneğin code'u.") },
        ["code"]);

    private static readonly OpenAiTool SaveCustomerDefinition = Tool(SaveCustomerTool,
        "Müşterinin ad, soyad, cep telefonu ve e-postasını kaydeder; telefon doğrulanmadıysa 6 haneli kod SMS'i gönderir.",
        new()
        {
            ["first_name"] = Text("Ad."),
            ["last_name"] = Text("Soyad."),
            ["phone"] = Text("Cep telefonu (05XX XXX XX XX)."),
            ["email"] = Text("E-posta."),
        },
        ["first_name", "last_name", "phone", "email"]);

    private static readonly OpenAiTool UseSavedCustomerDefinition = Tool(UseSavedCustomerTool,
        "Müşteri sitedeki kayıtlı bilgileriyle (saved_customer adımı) devam etmeyi onayladı.");

    private static readonly OpenAiTool VerifyCodeDefinition = Tool(VerifyCodeTool,
        "Müşterinin yazdığı 6 haneli telefon doğrulama kodunu doğrular.",
        new() { ["code"] = Text("Müşterinin yazdığı kod.") },
        ["code"]);

    private static readonly OpenAiTool ResendCodeDefinition = Tool(ResendCodeTool, "Doğrulama kodunu yeniden gönderir (kod gelmediyse).");

    private static readonly OpenAiTool AddressOptionsDefinition = Tool(AddressOptionsTool,
        "Adres listesi: district verilmezse ilin ilçeleri, verilirse ilçenin mahalleleri. query ile ada göre daraltılır.",
        new()
        {
            ["city"] = Text("İl (örn. \"İstanbul\")."),
            ["district"] = Text("İlçe (mahalleler için)."),
            ["query"] = Text("Müşterinin yazdığı ilçe / mahalle adı (daraltmak için)."),
        },
        ["city"]);

    private static readonly OpenAiTool SaveAddressDefinition = Tool(SaveAddressTool,
        "Teslimat adresini kaydeder (fatura adresi de aynıdır). İl, ilçe ve mahalle listedeki adlarıdır.",
        new()
        {
            ["city"] = Text("İl."),
            ["district"] = Text("İlçe."),
            ["quarter"] = Text("Mahalle (listede yoksa boş)."),
            ["address"] = Text("Açık adres: sokak / cadde, bina ve daire no."),
            ["zip_code"] = Text("Posta kodu (müşteri yazdıysa)."),
            ["recipient_first_name"] = Text("Alıcı müşterinin kendisi değilse alıcının adı."),
            ["recipient_last_name"] = Text("Alıcının soyadı."),
            ["recipient_phone"] = Text("Alıcının cep telefonu."),
        },
        ["city", "district", "address"]);

    private static readonly OpenAiTool UseSavedAddressDefinition = Tool(UseSavedAddressTool,
        "Müşterinin sitede kayıtlı adreslerinden seçtiğini kullanır (saved_address adımı).",
        new() { ["address_id"] = Text("saved_address adımındaki address_id.") },
        ["address_id"]);

    private static readonly OpenAiTool ConfirmOrderDefinition = Tool(ConfirmOrderTool,
        "Gönderilen özetteki siparişi verir. Yalnız müşteri özeti gördükten sonra açıkça onayladıysa kullanılır.",
        new() { ["note"] = Text("Müşterinin siparişe eklemek istediği not (varsa).") });

    private static readonly OpenAiTool CheckoutLinkDefinition = Tool(CheckoutLinkTool,
        "Kartla ödemek isteyen müşteriye sepetteki ürünlerin sitedeki ödeme bağlantısını (ya da ürün kartlarını) gönderir.");
}
