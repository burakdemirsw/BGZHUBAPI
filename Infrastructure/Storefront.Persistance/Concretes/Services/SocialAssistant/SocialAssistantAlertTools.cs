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

namespace Storefront.Persistance.Concretes.Services.SocialAssistant;

/// <summary>
/// "Gelince haber ver" ve "fiyatı düşünce haber ver": Web Sitesi AI Asistanı'nın servisleriyle kaydedilir (aynı SMS terminali, aynı
/// bekleme süresi ve telefon başına sınır; Haber Bekleyenler ekranında görünür). Sitede kart ve düğme vardır; sosyal medyada düğme
/// olmadığından telefon mesajla sorulur ve araç kaydeder. Kaydın sohbeti bu yazışmadır.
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

        builder.AppendLine();
        builder.AppendLine("HABER VERME (SMS)");
        if (canStock)
            builder.AppendLine($"- Stokta olmayan ürünün ya da bedenin yeniden gelip gelmeyeceğini bilmezsin; söz verme, tarih söyleme. Müşteri istediği beden / renk stokta yoksa ya da gelince haber verilmesini isterse, gelirse telefonuna SMS ile haber verebileceğini söyle. Kabul ederse hangi seçeneği beklediğini (ürün detayındaki variant_id, in_stock false olan) ve telefonunu al, {StockAlertTool} ile kaydet; isterse stoktaki benzer ürünleri de öner.");
        if (canPrice)
            builder.AppendLine($"- Müşteri stoktaki bir ürünü pahalı bulursa, indirime girip girmeyeceğini sorarsa ya da fiyatı düşünce haber verilmesini isterse indirim olup olmayacağını bilmediğini söyle; fiyat düşerse telefonuna SMS ile haber verebileceğini öner. Kabul ederse telefonunu al, {PriceAlertTool} ile kaydet. İndirim olacağını, ne zaman ya da ne kadar olacağını söyleme; her üründe kendiliğinden önerme.");
        builder.AppendLine("- Haber isteği yalnız araç \"saved\" dönünce kaydedilir: ondan önce \"kaydettim\" deme. Müşterinin telefonu kayıtlıysa yeniden isteme, aracı telefonsuz çağır.");
        if (SocialAssistantConsent.IsMissing(turn))
            builder.AppendLine($"- Telefonu kaydetmeden önce aydınlatma metnini paylaş ({turn.Widget.PrivacyNoticeUrl}) ve onayını sor; yalnız açıkça onaylarsa araca {SocialAssistantConsent.Argument} true ver.");
    }

    /// <inheritdoc />
    public IEnumerable<OpenAiTool> BuildTools(SocialAssistantTurn turn)
    {
        if (CanAlertStock(turn))
            yield return StockAlertDefinition;
        if (CanAlertPrice(turn))
            yield return PriceAlertDefinition;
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
    /// Telefon önce yazışmada kayıtlı olana (doğrulanan ya da müşterinin verdiği), yoksa araca yazılana bakılır. Kayıt başarılıysa
    /// yeni telefon yazışmaya da yazılır; müşteriden yeniden istenmez.
    /// </summary>
    private static async Task<string> RegisterAsync(
        RegisterAlert register, string action, JsonElement args, SocialAssistantTurn turn, CancellationToken cancellationToken)
    {
        var productId = StorefrontToolJson.GetString(args, "product_id");
        if (string.IsNullOrWhiteSpace(productId))
            return StorefrontToolJson.Serialize(new { error = "product_id boş olamaz." });

        var session = turn.Session;
        var hasPhone = StorefrontContactRules.TryNormalizeMobile(session.VerifiedPhone ?? session.VisitorPhone) is not null;
        var phoneText = StorefrontToolJson.GetString(args, "phone");
        if (!hasPhone)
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
                Phone: phoneText);
            var result = await register(turn.Widget, session, request, cancellationToken);
            if (!hasPhone)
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

    private static readonly OpenAiTool StockAlertDefinition = new()
    {
        Name = StockAlertTool,
        Description = "Stokta olmayan bir ürün seçeneği yeniden satışa girince müşteriye SMS ile haber verilmesini kaydeder.",
        Parameters = new OpenAiFunctionParameters
        {
            Properties = new Dictionary<string, OpenAiPropertyDefinition>
            {
                ["product_id"] = new() { Type = "string", Description = "Ürünün kimliği (araçlardan gelen product_id)." },
                ["variant_id"] = new() { Type = "string", Description = "Müşterinin beklediği, stokta olmayan seçeneğin kimliği (ürün detayındaki variant_id)." },
                ["phone"] = new() { Type = "string", Description = "Müşterinin cep telefonu; yazışmada kayıtlı telefon varsa boş bırak." },
                [SocialAssistantConsent.Argument] = new() { Type = "boolean", Description = SocialAssistantConsent.ArgumentDescription },
            },
            Required = ["product_id", "variant_id"],
        },
    };

    private static readonly OpenAiTool PriceAlertDefinition = new()
    {
        Name = PriceAlertTool,
        Description = "Stoktaki bir ürünün fiyatı bugünkünden düşerse müşteriye SMS ile haber verilmesini kaydeder.",
        Parameters = new OpenAiFunctionParameters
        {
            Properties = new Dictionary<string, OpenAiPropertyDefinition>
            {
                ["product_id"] = new() { Type = "string", Description = "Ürünün kimliği (araçlardan gelen product_id)." },
                ["phone"] = new() { Type = "string", Description = "Müşterinin cep telefonu; yazışmada kayıtlı telefon varsa boş bırak." },
                [SocialAssistantConsent.Argument] = new() { Type = "boolean", Description = SocialAssistantConsent.ArgumentDescription },
            },
            Required = ["product_id"],
        },
    };
}
