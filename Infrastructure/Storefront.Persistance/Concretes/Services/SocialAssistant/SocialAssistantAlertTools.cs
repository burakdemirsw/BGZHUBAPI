using System.Collections.Generic;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.Services;
using Domain.Exceptions;
using Storefront.Application.DTOs.Chat;
using Storefront.Application.Services;
using Storefront.Domain.Constants;
using Storefront.Domain.Entities;
using Storefront.Persistance.Concretes.Services.Chat;
using Storefront.Persistance.Concretes.Services.Common;
using Storefront.Persistance.Concretes.Services.ProductAlert;

namespace Storefront.Persistance.Concretes.Services.SocialAssistant;

/// <summary>
/// "Gelince haber ver" ve "fiyatı düşünce haber ver": Web Sitesi AI Asistanı'nın servisleriyle kaydedilir (aynı yol: SMS ve / veya
/// e-posta, aynı SMS terminali, aynı bekleme süresi ve kişi başına sınır; Haber Bekleyenler ekranında görünür). Sitede kart ve düğme
/// vardır; sosyal medyada düğme olmadığından telefon / e-posta adresi mesajla sorulur ve araç kaydeder. Kaydın sohbeti bu yazışmadır.
/// </summary>
internal sealed class SocialAssistantAlertTools(
    IStorefrontStockAlertService stockAlertService,
    IStorefrontPriceAlertService priceAlertService) : ISocialAssistantTools
{
    private const string StockAlertTool = "create_stock_alert";
    private const string PriceAlertTool = "create_price_alert";

    /// <inheritdoc />
    public Task PrepareAsync(SocialAssistantTurn turn, CancellationToken cancellationToken)
    {
        if (CanAlertStock(turn) || CanAlertPrice(turn))
            turn.MayAskContact = true;
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public void AppendRules(StringBuilder builder, SocialAssistantTurn turn)
    {
        var canStock = CanAlertStock(turn);
        var canPrice = CanAlertPrice(turn);
        if (!canStock && !canPrice)
            return;

        var channel = StorefrontProductAlertRules.Channel(turn.Widget);
        var (how, ask) = channel switch
        {
            StorefrontProductAlertChannels.Email => ("e-posta adresine haber", "e-posta adresini al"),
            StorefrontProductAlertChannels.Both => ("SMS ile ya da e-postayla haber", "SMS mi e-posta mı istediğini sor; telefonunu ya da e-posta adresini al"),
            _ => ("telefonuna SMS ile haber", "telefonunu al"),
        };
        builder.AppendLine();
        builder.AppendLine("HABER VERME");
        if (canStock)
            builder.AppendLine($"- Stokta olmayan ürünün ya da bedenin yeniden gelip gelmeyeceğini bilmezsin; söz verme, tarih söyleme. Müşteri istediği beden / renk stokta yoksa ya da gelince haber verilmesini isterse, gelirse {how} verebileceğini söyle. Kabul ederse hangi seçeneği beklediğini (ürün detayındaki variant_id, in_stock false olan) öğren, {ask}, {StockAlertTool} ile kaydet; isterse stoktaki benzer ürünleri de öner.");
        if (canPrice)
            builder.AppendLine($"- Müşteri stoktaki bir ürünü pahalı bulursa, indirime girip girmeyeceğini sorarsa ya da fiyatı düşünce haber verilmesini isterse indirim olup olmayacağını bilmediğini söyle; fiyat düşerse {how} verebileceğini öner. Kabul ederse {ask}, {PriceAlertTool} ile kaydet. İndirim olacağını, ne zaman ya da ne kadar olacağını söyleme; her üründe kendiliğinden önerme.");
        builder.AppendLine("- Haber isteği yalnız araç \"saved\" dönünce kaydedilir: ondan önce \"kaydettim\" deme.");
        if (StorefrontProductAlertChannels.AllowsSms(channel))
            builder.AppendLine("- SMS ile haber istenirse ve müşterinin telefonu kayıtlıysa yeniden isteme, aracı telefonsuz çağır.");
        if (SocialAssistantConsent.IsMissing(turn))
            builder.AppendLine($"- Telefonu ya da e-posta adresini kaydetmeden önce aydınlatma metnini paylaş ({turn.Widget.PrivacyNoticeUrl}) ve onayını sor; yalnız açıkça onaylarsa araca {SocialAssistantConsent.Argument} true ver.");
    }

    /// <inheritdoc />
    public IEnumerable<OpenAiTool> BuildTools(SocialAssistantTurn turn)
    {
        var channel = StorefrontProductAlertRules.Channel(turn.Widget);
        if (CanAlertStock(turn))
            yield return Definition(StockAlertTool,
                "Stokta olmayan bir ürün seçeneği yeniden satışa girince müşteriye haber verilmesini kaydeder.", channel, withVariant: true);
        if (CanAlertPrice(turn))
            yield return Definition(PriceAlertTool,
                "Stoktaki bir ürünün fiyatı bugünkünden düşerse müşteriye haber verilmesini kaydeder.", channel, withVariant: false);
    }

    /// <inheritdoc />
    public async Task<string?> TryExecuteAsync(string name, JsonElement args, SocialAssistantTurn turn, CancellationToken cancellationToken)
        => name switch
        {
            StockAlertTool when CanAlertStock(turn) => await RegisterAsync(stockAlertService.RegisterAsync, StorefrontCodes.ChatActions.CreateStockAlert, args, turn, cancellationToken),
            PriceAlertTool when CanAlertPrice(turn) => await RegisterAsync(priceAlertService.RegisterAsync, StorefrontCodes.ChatActions.CreatePriceAlert, args, turn, cancellationToken),
            _ => null,
        };

    private bool CanAlertStock(SocialAssistantTurn turn) => turn.HasProducts && stockAlertService.IsEnabled(turn.Widget);

    private bool CanAlertPrice(SocialAssistantTurn turn) => turn.HasProducts && priceAlertService.IsEnabled(turn.Widget);

    private delegate Task<StorefrontActionResult> RegisterAlert(
        StorefrontWidget widget, StorefrontChatSession session, StorefrontChatActionRequest request,
        CancellationToken cancellationToken);

    /// <summary>
    /// E-posta yolu açıksa ve adres yazıldıysa (yalnız e-posta açıksa her zaman) haber adrese gider. Değilse telefon önce yazışmada
    /// kayıtlı olana (doğrulanan ya da müşterinin verdiği), yoksa araca yazılana bakılır; kayıt başarılıysa yeni telefon yazışmaya da
    /// yazılır, müşteriden yeniden istenmez.
    /// </summary>
    private static async Task<string> RegisterAsync(
        RegisterAlert register, string action, JsonElement args, SocialAssistantTurn turn, CancellationToken cancellationToken)
    {
        var productId = StorefrontToolJson.GetString(args, "product_id");
        if (string.IsNullOrWhiteSpace(productId))
            return StorefrontToolJson.Serialize(new { error = "product_id boş olamaz." });

        var channel = StorefrontProductAlertRules.Channel(turn.Widget);
        var emailText = StorefrontProductAlertChannels.AllowsEmail(channel) ? StorefrontToolJson.GetString(args, "email") : null;
        var useEmail = channel == StorefrontProductAlertChannels.Email || !string.IsNullOrWhiteSpace(emailText);
        var session = turn.Session;
        var hasPhone = !useEmail && StorefrontContactRules.TryNormalizeMobile(session.VerifiedPhone ?? session.VisitorPhone) is not null;
        var phoneText = useEmail ? null : StorefrontToolJson.GetString(args, "phone");
        if (useEmail)
        {
            if (string.IsNullOrWhiteSpace(emailText))
                return StorefrontToolJson.Serialize(new { error = "Müşterinin e-posta adresi yok; e-posta adresini sor." });
            if (StorefrontContactRules.TryNormalizeEmail(emailText) is null)
                return StorefrontToolJson.Serialize(new { error = "E-posta adresi geçersiz; doğru adresi sor." });
            if (SocialAssistantConsent.Require(args, turn, "E-posta adresini") is { } consentError)
                return consentError;
        }
        else if (!hasPhone)
        {
            if (string.IsNullOrWhiteSpace(phoneText))
                return StorefrontToolJson.Serialize(new { error = "Müşterinin telefonu yok; cep telefonunu sor." });
            if (StorefrontContactRules.TryNormalizeMobile(phoneText) is null)
                return StorefrontToolJson.Serialize(new { error = "Telefon geçersiz: Türkiye cep telefonu olmalı (05XX XXX XX XX)." });
            if (SocialAssistantConsent.Require(args, turn) is { } consentError)
                return consentError;
        }

        try
        {
            var request = new StorefrontChatActionRequest(
                string.Empty, string.Empty, action, productId.Trim(),
                VariantId: StorefrontToolJson.GetString(args, "variant_id")?.Trim(),
                Phone: phoneText,
                Email: useEmail ? emailText : null);
            var result = await register(turn.Widget, session, request, cancellationToken);
            if (useEmail)
                SocialAssistantConsent.Accept(args, turn);
            else if (!hasPhone)
            {
                session.VisitorPhone = StorefrontContactRules.TryNormalizeMobile(phoneText);
                SocialAssistantConsent.Accept(args, turn);
            }
            return StorefrontToolJson.Serialize(new { status = "saved", note = result.Text });
        }
        catch (AppException ex)
        {
            return StorefrontToolJson.Serialize(new { error = ex.Message });
        }
    }

    /// <summary>Aracın tanımı: yalnız açık olan yolun alanı (telefon / e-posta) yazılır.</summary>
    private static OpenAiTool Definition(string name, string description, string? channel, bool withVariant)
    {
        var properties = new Dictionary<string, OpenAiPropertyDefinition>
        {
            ["product_id"] = new() { Type = "string", Description = "Ürünün kimliği (araçlardan gelen product_id)." },
        };
        if (withVariant)
            properties["variant_id"] = new() { Type = "string", Description = "Müşterinin beklediği, stokta olmayan seçeneğin kimliği (ürün detayındaki variant_id)." };
        if (StorefrontProductAlertChannels.AllowsSms(channel))
            properties["phone"] = new() { Type = "string", Description = "SMS ile haber için müşterinin cep telefonu; yazışmada kayıtlı telefon varsa boş bırak." };
        if (StorefrontProductAlertChannels.AllowsEmail(channel))
            properties["email"] = new()
            {
                Type = "string",
                Description = channel == StorefrontProductAlertChannels.Email
                    ? "Haberin gideceği e-posta adresi."
                    : "Müşteri e-postayla haber isterse e-posta adresi; SMS isterse boş bırak.",
            };
        properties[SocialAssistantConsent.Argument] = new() { Type = "boolean", Description = SocialAssistantConsent.ArgumentDescription };
        return new OpenAiTool
        {
            Name = name,
            Description = description,
            Parameters = new OpenAiFunctionParameters
            {
                Properties = properties,
                Required = withVariant ? ["product_id", "variant_id"] : ["product_id"],
            },
        };
    }
}
