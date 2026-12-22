using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Storefront.Application.DTOs.Catalog;
using Storefront.Application.DTOs.Chat;
using Storefront.Domain.Constants;
using Storefront.Domain.Entities;
using Storefront.Persistance.Concretes.Services.Chat;
using Storefront.Persistance.Concretes.Services.Common;
using Storefront.Persistance.Concretes.Services.ProductAlert;

namespace Storefront.Persistance.Concretes.Services.SocialAssistant;

/// <summary>
/// Sunucunun yazdığı sipariş mesajının türü. Server: her zaman gider (sipariş özeti, siparişin sonucu). OrderChoice: siparişin seçimli
/// adımı; düğmeleri "Sipariş adımlarında seçim düğmeleri" açıkken gider. CartChoice: ürün / beden seçimi; düğmeleri "Sepete ekle
/// düğmeleri" açıkken gider. Ask: yazarak cevaplanan adım (müşteri bilgisi, adres); AI'lı cevapta soruyu AI sorar, düğmeye basılarak
/// gelinen adımda sunucu sorar.
/// </summary>
internal enum SocialPromptKind
{
    Server,
    OrderChoice,
    CartChoice,
    Ask,
}

/// <summary>Sipariş adımının mesajı: adım, metin (tutar ve adres modelden geçmez) ve düğmeler.</summary>
internal sealed record SocialOrderPrompt(string Step, string Text, IReadOnlyList<SocialQuickReply> Options, SocialPromptKind Kind)
{
    public SocialFollowUp ToFollowUp(bool withOptions = true) => new(Text, withOptions ? Options : [], Step);
}

/// <summary>Müşterinin bastığı düğme: sunulduğu adım, düğmenin kodu ve o mesajdaki bütün düğmeler (hata olursa yeniden sunulur).</summary>
internal sealed record SocialOrderChoice(string? Step, string Payload, IReadOnlyList<SocialQuickReply> Offered);

/// <summary>Yazışmanın durumunda saklanan son düğmeler (OfferedOptionsJson).</summary>
internal sealed record SocialOfferedOptions(string? Step, IReadOnlyList<SocialQuickReply> Options);

/// <summary>
/// Sohbetten siparişin düğmeleri: adlar, kodlar ve müşterinin mesajının bir düğmeyle eşleşmesi. Instagram ve WhatsApp düğmeye basılınca
/// düğmenin yazısını müşterinin mesajı olarak gönderir (Instagram'da mesajlar okunarak alındığı için düğmenin kodu gelmez): seçim,
/// yazışmanın durumunda saklanan son düğmelerin yazısıyla bulunur. Yazılar 20 karakteri geçmez (kanallar daha uzununu kısaltır).
/// </summary>
internal static class SocialOrderOptions
{
    public const int MaxTitleLength = 20;

    /// <summary>Düğmeli mesajın en uzun metni (Instagram 1000, WhatsApp 1024 karakter).</summary>
    public const int MaxPromptLength = 1000;

    public const string ConfirmTitle = "Onaylıyorum";
    public const string EditTitle = "Düzelt";

    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static class Steps
    {
        public const string Products = "products";
        public const string Variant = "variant";
        public const string CartAdded = "cart_added";
        public const string Cart = "cart";
        public const string Shopping = "shopping";
        public const string Payment = "payment";
        public const string SiteCheckout = "site_checkout";
        public const string SavedCustomer = "saved_customer";
        public const string Customer = "customer";
        public const string VerifyPhone = "verify_phone";
        public const string SavedAddress = "saved_address";
        public const string Address = "address";
        public const string Summary = "summary";
        public const string Result = "result";
    }

    /// <summary>Düğme kodları; ürün, ödeme ve adres kodu "|" ile eklenir (ADD|ürün|varyant).</summary>
    public static class Payloads
    {
        public const string Add = "ADD";
        public const string Cart = "CART";
        public const string Shop = "SHOP";
        public const string Checkout = "CHECKOUT";
        public const string Pay = "PAY";
        public const string SavedCustomer = "CUSTOMER_SAVED";
        public const string NewCustomer = "CUSTOMER_NEW";
        public const string Code = "CODE";
        public const string ResendCode = "CODE_RESEND";
        public const string SavedAddress = "ADDRESS";
        public const string NewAddress = "ADDRESS_NEW";
        public const string Confirm = "ORDER_CONFIRM";
        public const string Edit = "ORDER_EDIT";

        public static string With(string kind, params string?[] values)
            => string.Join("|", new[] { kind }.Concat(values.Where(v => !string.IsNullOrWhiteSpace(v)).Select(v => v!.Trim())));

        /// <summary>Kodun türü ve değerleri ("ADD|123|456" → ADD, [123, 456]).</summary>
        public static (string Kind, string[] Values) Read(string payload)
        {
            var parts = payload.Split('|', 3);
            return (parts[0], parts[1..]);
        }
    }

    /// <summary>Kanalın düğme yazısı: en çok 20 karakter, uzunsa "…" ile kısaltılır.</summary>
    public static string Title(string text)
    {
        var value = string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        return value.Length <= MaxTitleLength ? value : value[..(MaxTitleLength - 1)].TrimEnd() + "…";
    }

    /// <summary>Kısaltılınca aynı yazıya düşen düğmeler numaralanır (yazı seçimi bulmanın tek yoludur); en çok max düğme.</summary>
    public static IReadOnlyList<SocialQuickReply> Unique(IEnumerable<SocialQuickReply> options, int max)
    {
        var list = options.Select(o => o with { Title = Title(o.Title) }).Where(o => o.Title.Length > 0).Take(max).ToList();
        var duplicated = list.GroupBy(o => o.Title, StringComparer.Create(Turkish, true)).Any(g => g.Count() > 1);
        return duplicated ? list.Select((o, i) => o with { Title = Title($"{i + 1}. {o.Title}") }).ToList() : list;
    }

    /// <summary>Düğmeli ya da adımı bekleyen mesaj saklanır; düz cevapta durum silinir (null).</summary>
    public static string? Serialize(SocialFollowUp? followUp)
        => followUp is { } f && (f.Options.Count > 0 || f.Step is not null)
            ? JsonSerializer.Serialize(new SocialOfferedOptions(f.Step, f.Options), Json)
            : null;

    /// <summary>
    /// Müşterinin cevaplanmamış tek mesajı son sunulan düğmelerden birinin yazısıysa (ya da kod beklenirken yalnız rakamsa) seçim; değilse
    /// null (mesaj AI'a gider). Düğmeler gönderilmeden önce yazılmış mesaj seçim sayılmaz.
    /// </summary>
    public static SocialOrderChoice? Match(SocialAssistantConversation state, IReadOnlyList<SocialThreadMessage> unanswered)
    {
        if (state.OfferedOptionsJson is not { Length: > 0 } json || state.OptionsOfferedDate is not { } offeredDate || unanswered.Count != 1)
            return null;

        var message = unanswered[0];
        if (message.Role != SocialMessageRole.Customer || message.Attachment is not null || message.SentDate <= offeredDate)
            return null;

        SocialOfferedOptions? offered;
        try
        {
            offered = JsonSerializer.Deserialize<SocialOfferedOptions>(json, Json);
        }
        catch (JsonException)
        {
            return null;
        }
        if (offered is null)
            return null;

        var options = offered.Options ?? [];
        var text = Title(message.Text);
        if (options.FirstOrDefault(o => string.Compare(o.Title, text, Turkish, CompareOptions.IgnoreCase) == 0) is { } option)
            return new SocialOrderChoice(offered.Step, option.Payload, options);
        if (offered.Step == Steps.VerifyPhone && ReadCode(message.Text) is { } code)
            return new SocialOrderChoice(offered.Step, Payloads.With(Payloads.Code, code), options);
        // Instagram'da düğmeler bilgisayarda görünmez: numaralı seçimde müşteri yalnız numarayı yazabilir ("2").
        if (offered.Step != Steps.VerifyPhone && ReadNumber(message.Text) is { } number
            && options.FirstOrDefault(o => o.Title.StartsWith(number + ". ", StringComparison.Ordinal)) is { } numbered)
            return new SocialOrderChoice(offered.Step, numbered.Payload, options);
        return null;
    }

    /// <summary>Seçeneğin numarası: yalnız 1-2 haneli sayı (sonunda nokta / parantez olabilir); değilse null.</summary>
    private static string? ReadNumber(string text)
    {
        var value = text.Trim().TrimEnd('.', ')').Trim();
        return value.Length is >= 1 and <= 2 && value.All(char.IsAsciiDigit) && value.TrimStart('0') is { Length: > 0 } number ? number : null;
    }

    /// <summary>Doğrulama kodu: yalnız rakamlardan (arada boşluk / tire olabilir) 4-8 hane; değilse null.</summary>
    private static string? ReadCode(string text)
    {
        var digits = new string(text.Where(c => !char.IsWhiteSpace(c) && c != '-').ToArray());
        return digits.Length is >= 4 and <= 8 && digits.All(char.IsAsciiDigit) ? digits : null;
    }
}

/// <summary>
/// Sipariş adımlarının müşteriye giden metinleri ve düğmeleri. Hem AI'lı cevap (araç çıktısından sonra) hem düğmeye basılarak AI'sız
/// ilerleyen adım bunları kullanır; ikisi aynı sözleri yazar.
/// </summary>
internal static class SocialOrderPrompts
{
    private static readonly SocialQuickReply Complete = new("Siparişi tamamla", SocialOrderOptions.Payloads.Checkout);
    private static readonly SocialQuickReply KeepShopping = new("Alışverişe devam", SocialOrderOptions.Payloads.Shop);
    private static readonly SocialQuickReply ShowCart = new("Sepeti göster", SocialOrderOptions.Payloads.Cart);

    public static SocialOrderPrompt CartAdded(StorefrontCartAddedCard added)
    {
        var name = Name(added.ProductName, added.VariantLabel);
        var quantity = added.Quantity > 1 ? $"{added.Quantity} adet " : string.Empty;
        return new SocialOrderPrompt(
            SocialOrderOptions.Steps.CartAdded,
            Fit($"{quantity}{name} sepetinize eklendi 🛒 Sepetinizde {added.CartItemCount} ürün var, toplam {Price(added.CartTotal, added.CurrencyCode)}."),
            [Complete, KeepShopping, ShowCart],
            SocialPromptKind.OrderChoice);
    }

    /// <summary>Sepet; changes doluysa (stok kontrolünde değiştiyse) önce değişenler yazılır.</summary>
    public static SocialOrderPrompt Cart(StorefrontCartCard cart, IReadOnlyList<string>? changes = null)
    {
        var notice = changes is { Count: > 0 } ? "Stok kontrolünde sepetiniz değişti: " + string.Join(" ", changes) : null;
        if (cart.Lines.Count == 0)
        {
            var empty = notice is null ? "Sepetiniz boş. Ne aradığınızı yazın, hemen bulayım." : $"{notice}\nSepetinizde ürün kalmadı. Ne aradığınızı yazın, benzerini bulayım.";
            return new SocialOrderPrompt(SocialOrderOptions.Steps.Cart, Fit(empty), [], SocialPromptKind.OrderChoice);
        }

        var lines = cart.Lines.Select(l => $"{l.Quantity} x {Name(l.ProductName, l.VariantLabel)}: {Price(l.LineTotal, cart.CurrencyCode)}").ToList();
        var footer = $"Toplam: {Price(cart.Total, cart.CurrencyCode)}\nAdedi değiştirmek ya da ürün çıkarmak isterseniz yazmanız yeterli.";
        var head = notice is null ? "Sepetiniz" : $"{notice}\n\nSepetiniz";
        return new SocialOrderPrompt(SocialOrderOptions.Steps.Cart, FitLines(head, lines, footer), [Complete, KeepShopping], SocialPromptKind.OrderChoice);
    }

    public static SocialOrderPrompt Shopping()
        => new(SocialOrderOptions.Steps.Shopping, "Başka neye bakmak istersiniz? Ürünün adını ya da ne aradığınızı yazmanız yeterli.", [], SocialPromptKind.Ask);

    /// <summary>Ödeme yöntemleri; banka bilgisi sipariş onaylanınca gider, burada yalnız kapıda ödeme ücreti gibi notlar yazılır.</summary>
    public static SocialOrderPrompt Payment(StorefrontPaymentOptionsCard payments, int maxOptions)
    {
        var notes = payments.Options
            .Where(o => o.Code != StorefrontCodes.PaymentMethods.BankTransfer && !StorefrontPaymentRules.IsSiteCheckout(o.Code) && !string.IsNullOrWhiteSpace(o.Description))
            .Select(o => $"{o.Name}: {o.Description!.Trim()}")
            .Append(payments.Notice)
            .Where(n => !string.IsNullOrWhiteSpace(n))
            .Select(n => n!.Trim());
        var text = string.Join("\n", new[] { "Ödemeyi nasıl yapmak istersiniz?" }.Concat(notes));
        var options = SocialOrderOptions.Unique(payments.Options.Select(o => new SocialQuickReply(o.Name, SocialOrderOptions.Payloads.With(SocialOrderOptions.Payloads.Pay, o.Code))), maxOptions);
        return new SocialOrderPrompt(SocialOrderOptions.Steps.Payment, Fit(text), options, SocialPromptKind.OrderChoice);
    }

    /// <summary>Kartla ödeme sitededir: sepet bağlantısı (Shopify) ya da ürünlerin kartları bu mesajdan önce gider.</summary>
    public static SocialOrderPrompt SiteCheckout(bool isCartLink, string? couponCode)
    {
        var text = isCartLink
            ? "Kartla ödemeyi sitede yapabilirsiniz: ürünleriniz sepette hazır, karta dokununca ödeme sayfası açılır."
            : "Kartla ödemeyi sitede yapabilirsiniz: kartlardaki \"Sitede aç\"tan ürünleri aynı beden / renkle sepete ekleyip ödemeyi tamamlayabilirsiniz.";
        if (couponCode is { Length: > 0 } code)
            text += isCartLink ? " Kuponunuz da uygulanmış olur." : $" {code} kuponunu ödeme adımında girebilirsiniz.";
        return new SocialOrderPrompt(SocialOrderOptions.Steps.SiteCheckout, text, [], SocialPromptKind.Ask);
    }

    public static SocialOrderPrompt SavedCustomer(StorefrontSavedCustomer saved)
    {
        var details = new[] { saved.Name, saved.Phone, saved.Email }.Where(v => !string.IsNullOrWhiteSpace(v));
        return new SocialOrderPrompt(
            SocialOrderOptions.Steps.SavedCustomer,
            Fit($"Sitede kayıtlı bilgileriniz:\n{string.Join("\n", details)}\nBu bilgilerle devam edelim mi?"),
            [new SocialQuickReply("Evet, devam et", SocialOrderOptions.Payloads.SavedCustomer), new SocialQuickReply("Başka bilgi gir", SocialOrderOptions.Payloads.NewCustomer)],
            SocialPromptKind.OrderChoice);
    }

    /// <summary>Bilgilerin sorusu; trustedPhone (WhatsApp numarası) varsa telefon sorulmaz, o numara kullanılır (kod gitmez).</summary>
    public static SocialOrderPrompt Customer(string? trustedPhone = null)
        => new(SocialOrderOptions.Steps.Customer,
            trustedPhone is null
                ? "Siparişiniz için adınızı, soyadınızı, cep telefonunuzu ve e-posta adresinizi yazar mısınız? Telefonunuza bir doğrulama kodu göndereceğiz."
                : $"Siparişiniz için adınızı, soyadınızı ve e-posta adresinizi yazar mısınız? Telefon olarak WhatsApp numaranızı ({StorefrontContactRules.FormatMobile(trustedPhone)}) kullanacağız; başka bir numara isterseniz onu da yazın.",
            [], SocialPromptKind.Ask);

    public static SocialOrderPrompt Verification(StorefrontPhoneVerificationCard verification)
        => new(SocialOrderOptions.Steps.VerifyPhone,
            $"{verification.MaskedPhone} numarasına 6 haneli bir doğrulama kodu gönderdik. Kodu buraya yazar mısınız?",
            verification.CanResend ? [new SocialQuickReply("Kod gelmedi", SocialOrderOptions.Payloads.ResendCode)] : [],
            SocialPromptKind.OrderChoice);

    public static SocialOrderPrompt SavedAddresses(StorefrontSavedAddressesCard addresses, int maxOptions)
    {
        var shown = addresses.Options.Take(Math.Max(maxOptions - 1, 1)).ToList();
        var lines = shown.Select((o, i) => string.IsNullOrWhiteSpace(o.Description) ? $"{i + 1}. {o.Title}" : $"{i + 1}. {o.Title}: {o.Description.Trim()}").ToList();
        var options = shown
            .Select((o, i) => new SocialQuickReply(SocialOrderOptions.Title($"{i + 1}. {o.Title}"), SocialOrderOptions.Payloads.With(SocialOrderOptions.Payloads.SavedAddress, o.Id)))
            .Append(new SocialQuickReply("Yeni adres", SocialOrderOptions.Payloads.NewAddress))
            .ToList();
        return new SocialOrderPrompt(
            SocialOrderOptions.Steps.SavedAddress,
            FitLines("Sitede kayıtlı adresleriniz:", lines, "Siparişiniz hangi adrese gönderilsin? Başka bir adres için \"Yeni adres\"e dokunun."),
            options,
            SocialPromptKind.OrderChoice);
    }

    public static SocialOrderPrompt Address()
        => new(SocialOrderOptions.Steps.Address,
            "Teslimat adresinizi yazar mısınız? İl, ilçe, mahalle ve açık adres (sokak, bina ve daire no) yeterli. Alıcı siz değilseniz alıcının adını ve telefonunu da ekleyin.",
            [], SocialPromptKind.Ask);

    /// <summary>
    /// Gösterilen ürünlerin "sepete ekle" düğmeleri: kartlar numaralanır, stoktaki her ürün için "1. Ürün adı" düğmesi gider (kartlar
    /// kanalda yana kaydığından düğme kartın altında durmaz, numarayla eşleşir).
    /// </summary>
    public static SocialOrderPrompt? Products(SocialAssistantTurn turn)
    {
        var products = turn.CardProducts.Where(p => p.CardIndex < turn.Cards.Count).OrderBy(p => p.CardIndex).ToList();
        if (!products.Any(p => p.IsInStock))
            return null;

        var options = new List<SocialQuickReply>();
        for (var i = 0; i < products.Count; i++)
        {
            var product = products[i];
            var number = $"{i + 1}. ";
            turn.Cards[product.CardIndex] = turn.Cards[product.CardIndex] with { Title = number + turn.Cards[product.CardIndex].Title };
            if (product.IsInStock)
                options.Add(new SocialQuickReply(SocialOrderOptions.Title(number + product.Name), SocialOrderOptions.Payloads.With(SocialOrderOptions.Payloads.Add, product.ProductId)));
        }

        return new SocialOrderPrompt(
            SocialOrderOptions.Steps.Products,
            options.Count == 1
                ? "Sepete eklemek isterseniz aşağıdaki düğmeye dokunun ya da ürünün numarasını yazın."
                : "Sepete eklemek istediğiniz ürünün numarasına dokunun ya da numarasını yazın (örn. 1).",
            options.Take(turn.Request.Channel.MaxQuickReplies).ToList(),
            SocialPromptKind.CartChoice);
    }

    /// <summary>Stoktaki beden / renkler; düğmeye sığmayacak kadar çoksa adları yazılır, müşteri yazarak seçer (AI sepete ekler).</summary>
    public static SocialOrderPrompt Variants(StorefrontCatalogProductModel product, IReadOnlyList<StorefrontCatalogVariantModel> available, int maxOptions)
    {
        var labels = available.Select(v => string.IsNullOrWhiteSpace(v.Label) ? v.ExternalVariantId : v.Label.Trim()).ToList();
        if (available.Count > maxOptions)
        {
            return new SocialOrderPrompt(
                SocialOrderOptions.Steps.Variant,
                Fit($"{product.Name} stokta şu seçeneklerle var: {string.Join(", ", labels)}. Hangisini istersiniz?"),
                [],
                SocialPromptKind.CartChoice);
        }

        var options = SocialOrderOptions.Unique(
            available.Select((v, i) => new SocialQuickReply(labels[i], SocialOrderOptions.Payloads.With(SocialOrderOptions.Payloads.Add, product.ExternalProductId, v.ExternalVariantId))),
            maxOptions);
        return new SocialOrderPrompt(SocialOrderOptions.Steps.Variant, Fit($"{product.Name} için beden / renk seçin:"), options, SocialPromptKind.CartChoice);
    }

    /// <summary>Hata (stok, kod hatalı…) aynı düğmelerle yeniden sorulur.</summary>
    public static SocialOrderPrompt Error(string message, SocialOrderChoice choice)
        => new(choice.Step ?? SocialOrderOptions.Steps.Cart, Fit(message), choice.Offered, SocialPromptKind.Server);

    public static string Name(string productName, string? variantLabel)
        => string.IsNullOrWhiteSpace(variantLabel) ? productName : $"{productName} ({variantLabel})";

    public static string Price(decimal amount, string currencyCode) => StorefrontProductAlertRules.PriceText(amount, currencyCode);

    public static string Fit(string text, int maxLength = SocialOrderOptions.MaxPromptLength)
        => text.Length <= maxLength ? text : text[..(maxLength - 1)].TrimEnd() + "…";

    /// <summary>Başlık, satırlar ve son söz; sığmazsa satırlar azaltılır ("ve 3 ürün daha").</summary>
    private static string FitLines(string head, IReadOnlyList<string> lines, string footer)
    {
        for (var shown = lines.Count; shown >= 1; shown--)
        {
            IReadOnlyList<string> body = shown == lines.Count ? lines : [.. lines.Take(shown), $"ve {lines.Count - shown} tane daha"];
            var text = $"{head}\n{string.Join("\n", body)}\n\n{footer}";
            if (text.Length <= SocialOrderOptions.MaxPromptLength)
                return text;
        }
        return Fit($"{head}\n{lines.FirstOrDefault()}\n\n{footer}");
    }
}

/// <summary>Cevapta gösterilen ürün kartı: kartın sırası, ürünün kimliği ve adı (sepete ekle düğmesi için).</summary>
internal sealed record SocialCardProduct(int CardIndex, string ProductId, string Name, bool IsInStock);

/// <summary>
/// Düğmeye basılarak ilerleyen sipariş (Ayarlar → Sipariş İşlemleri: "Sepete ekle düğmeleri", "Sipariş adımlarında seçim düğmeleri").
/// Müşteri son sunulan düğmelerden birine bastıysa iş AI'sız yapılır (kredi düşmez): ürün sepete eklenir, beden / renk sorulur, sepet
/// gösterilir, sipariş başlatılır, ödeme / kayıtlı bilgi / adres seçilir, kod doğrulanır ya da yeniden gönderilir, özet onaylanır. İşler
/// sohbetten siparişin araçlarıyla yapılır (aynı kurallar). Yapılamazsa (ürün tükendi, adım tanınmadı, "Düzelt") null döner, mesajı AI
/// cevaplar.
/// </summary>
internal sealed class SocialAssistantOrderButtons(
    SocialAssistantCheckoutTools checkoutTools,
    StorefrontProductToolkit productTools,
    ILogger<SocialAssistantOrderButtons> logger)
{
    public async Task<SocialAssistantReply?> TryReplyAsync(SocialAssistantRequest request, SocialOrderChoice choice, CancellationToken cancellationToken)
    {
        var setting = request.Setting;
        var (kind, values) = SocialOrderOptions.Payloads.Read(choice.Payload);
        var isCartChoice = kind == SocialOrderOptions.Payloads.Add;
        if (!setting.IsOrderEnabled || !(isCartChoice ? setting.IsAddToCartButtonsEnabled : setting.IsOrderButtonsEnabled) || kind == SocialOrderOptions.Payloads.Edit)
            return null;

        var turn = new SocialAssistantTurn(request) { HasProducts = setting.CompanyExtensionId is not null };
        try
        {
            await checkoutTools.PrepareAsync(turn, cancellationToken);
            if (!turn.HasCheckout)
                return null;

            switch (kind)
            {
                case SocialOrderOptions.Payloads.Add when values.Length > 0:
                    await AddAsync(turn, values[0], values.ElementAtOrDefault(1), cancellationToken);
                    break;
                case SocialOrderOptions.Payloads.Cart:
                    await checkoutTools.RunToolAsync(SocialAssistantCheckoutTools.ViewCartTool, null, turn, cancellationToken);
                    break;
                case SocialOrderOptions.Payloads.Shop:
                    turn.CheckoutPrompt = SocialOrderPrompts.Shopping();
                    break;
                case SocialOrderOptions.Payloads.Checkout:
                    await checkoutTools.RunToolAsync(SocialAssistantCheckoutTools.StartCheckoutTool, null, turn, cancellationToken);
                    break;
                case SocialOrderOptions.Payloads.Pay when values.Length > 0:
                    await checkoutTools.RunToolAsync(SocialAssistantCheckoutTools.SelectPaymentTool, new { code = values[0] }, turn, cancellationToken);
                    break;
                case SocialOrderOptions.Payloads.SavedCustomer:
                    await checkoutTools.RunToolAsync(SocialAssistantCheckoutTools.UseSavedCustomerTool, null, turn, cancellationToken);
                    break;
                case SocialOrderOptions.Payloads.NewCustomer:
                    turn.CheckoutPrompt = SocialOrderPrompts.Customer(turn.TrustedPhone);
                    break;
                case SocialOrderOptions.Payloads.ResendCode:
                    await checkoutTools.RunToolAsync(SocialAssistantCheckoutTools.ResendCodeTool, null, turn, cancellationToken);
                    break;
                case SocialOrderOptions.Payloads.Code when values.Length > 0:
                    await checkoutTools.RunToolAsync(SocialAssistantCheckoutTools.VerifyCodeTool, new { code = values[0] }, turn, cancellationToken);
                    break;
                case SocialOrderOptions.Payloads.SavedAddress when values.Length > 0:
                    await checkoutTools.RunToolAsync(SocialAssistantCheckoutTools.UseSavedAddressTool, new { address_id = values[0] }, turn, cancellationToken);
                    break;
                case SocialOrderOptions.Payloads.NewAddress:
                    turn.CheckoutPrompt = SocialOrderPrompts.Address();
                    break;
                case SocialOrderOptions.Payloads.Confirm:
                    await checkoutTools.RunToolAsync(SocialAssistantCheckoutTools.ConfirmOrderTool, null, turn, cancellationToken);
                    break;
                default:
                    return null;
            }

            // Ürün eklenemediyse (tükendi) AI benzerini önerir; öteki hatalar (kod hatalı, stok sınırı) aynı düğmelerle yeniden sorulur.
            var prompt = turn.CheckoutError is { } error
                ? isCartChoice ? null : SocialOrderPrompts.Error(error, choice)
                : turn.CheckoutPrompt;
            if (prompt is null)
                return null;

            var withOptions = prompt.Kind switch
            {
                SocialPromptKind.OrderChoice => setting.IsOrderButtonsEnabled,
                SocialPromptKind.CartChoice => setting.IsAddToCartButtonsEnabled,
                _ => true,
            };
            return new SocialAssistantReply(null, turn.Cards, IsAnswered: true, FollowUp: prompt.ToFollowUp(withOptions));
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Sosyal medya sipariş düğmesi işlenemedi, mesaj AI'a bırakılıyor. Conversation={ConversationId}, Payload={Payload}",
                request.Thread.ConversationId, choice.Payload);
            return null;
        }
        finally
        {
            turn.SaveSession();
        }
    }

    /// <summary>Tek beden / renk varsa (ya da seçildiyse) sepete eklenir; birden çok varsa stoktakiler sorulur.</summary>
    private async Task AddAsync(SocialAssistantTurn turn, string productId, string? variantId, CancellationToken cancellationToken)
    {
        if (variantId is null)
        {
            var product = await productTools.GetLiveProductAsync(productId, turn, cancellationToken);
            var available = product is { IsActive: true } ? product.ActiveVariants.Where(v => v.IsAvailable).ToList() : [];
            if (product is null || available.Count == 0)
                return;
            if (available.Count > 1)
            {
                turn.CheckoutPrompt = SocialOrderPrompts.Variants(product, available, turn.Request.Channel.MaxQuickReplies);
                return;
            }
            variantId = available[0].ExternalVariantId;
        }

        await checkoutTools.RunToolAsync(SocialAssistantCheckoutTools.AddToCartTool, new { product_id = productId, variant_id = variantId }, turn, cancellationToken);
    }
}
