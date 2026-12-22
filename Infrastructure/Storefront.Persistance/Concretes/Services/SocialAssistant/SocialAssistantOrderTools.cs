using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.Services;
using Domain.Exceptions;
using Storefront.Application.DTOs.Chat;
using Storefront.Application.Services;
using Storefront.Domain.Constants;
using Storefront.Persistance.Concretes.Services.Chat;
using Storefront.Persistance.Concretes.Services.Common;
using Storefront.Persistance.Concretes.Services.OrderStatus;

namespace Storefront.Persistance.Concretes.Services.SocialAssistant;

/// <summary>
/// Sipariş işlemleri: iade / değişim talebi (Sipariş Takip &amp; İade'ye düşer) ve iptal. Web Sitesi AI Asistanı'nın sipariş servisi
/// kullanılır (aynı kurallar): siparişteki telefona SMS kodu gider, müşteri kodu mesajla yazar, telefon doğrulanmadan sipariş
/// gösterilmez ve değiştirilmez. Sitedeki kartın ve formun bilgileri araca veri olarak döner; müşteriye mesajla sorulur.
/// Tutarın hesaba aktarıldığı (IBAN isteyen) iade bu kanalda açılmaz.
/// </summary>
internal sealed class SocialAssistantOrderTools(
    IStorefrontOrderStatusService orderStatusService,
    IStorefrontReturnService returnService,
    IStorefrontOrderCancelService cancelService) : ISocialAssistantTools
{
    private const string RequestCodeTool = "request_order_code";
    private const string VerifyCodeTool = "verify_order_code";
    private const string CancelOrderTool = "cancel_order";
    private const string ReturnFormTool = "get_return_form";
    private const string ExchangeOptionsTool = "get_exchange_options";
    private const string CreateReturnTool = "create_return";

    /// <summary>Sitedeki sohbetin metni kart / düğme / form der; asistan müşteriye kendi cümlesiyle yazar.</summary>
    private const string TextNote = "text sitedeki sohbet penceresi içindir (kart, düğme ya da form der); müşteriye ne yapacağını mesajla, kendi cümlenle söyle.";

    /// <inheritdoc />
    public Task PrepareAsync(SocialAssistantTurn turn, CancellationToken cancellationToken)
    {
        if (CanReturn(turn) || CanCancel(turn))
        {
            turn.HasOrderTools = true;
            turn.MayAskContact = true;
        }
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public void AppendRules(StringBuilder builder, SocialAssistantTurn turn)
    {
        var (canReturn, canCancel) = (CanReturn(turn), CanCancel(turn));
        if (!canReturn && !canCancel)
            return;

        var jobs = string.Join(" ya da ", new[]
        {
            canCancel ? "siparişini iptal etmek" : null,
            canReturn ? $"{StorefrontReturnKinds.Name(turn.Widget)} talebi açmak" : null,
        }.Where(j => j is not null));

        builder.AppendLine();
        builder.AppendLine("SİPARİŞ İŞLEMLERİ");
        if (turn.TrustedPhone is { } trusted)
            builder.AppendLine($"- Müşteri {jobs} isterse sipariş numarasını iste ve siparişi bu WhatsApp numarasıyla ({StorefrontContactRules.FormatMobile(trusted)}) verip vermediğini sor. Bu numara doğrulanmış sayılır: öyleyse {RequestCodeTool}'a phone olarak bunu ver, kod gitmez ve sipariş hemen gelir. Siparişte başka numara yazıyorsa o numarayı iste; {RequestCodeTool} ona SMS kodu gönderir, müşteri 6 haneli kodu yazınca {VerifyCodeTool} kullan. Kodu tahmin etme, başka yoldan isteme. Telefon doğrulanmadan siparişin bilgisini verme.");
        else
            builder.AppendLine($"- Müşteri {jobs} isterse sipariş numarasını ve siparişte yazan cep telefonunu iste; {RequestCodeTool} ile o telefona SMS kodu gönder. Müşteri 6 haneli kodu yazınca {VerifyCodeTool} kullan. Kodu tahmin etme, başka yoldan isteme. Telefon doğrulanmadan siparişin bilgisini verme.");
        builder.AppendLine($"- Araçların çıktısında {TextNote} card'daki bilgileri (ürünler, durum, iptal edilebilir mi, nedenler) kullan; kimlikleri (line_id, variant_id, cargo id) müşteriye yazma.");
        if (canCancel)
            builder.AppendLine($"- İptal: doğrulamadan sonra card'da iptal edilebilir görünen siparişte, hangi siparişin iptal edileceğini ve bunun geri alınamayacağını söyleyip açık onay iste; müşteri onaylarsa {CancelOrderTool} kullan. İptal edilemiyorsa nedenini söyle.");
        if (canReturn)
        {
            builder.AppendLine($"- {StorefrontReturnKinds.Title(turn.Widget)}: doğrulamadan sonra {ReturnFormTool} ile formu al. Hangi ürün(ler), kaç adet, neden (reasons) ve hangi işlem (actions) olduğunu mesajla sor; değişimde {ExchangeOptionsTool} ile yerine istenebilecek beden / renkleri al. Hepsi belli olunca özetle, onay iste, sonra {CreateReturnTool}.");
            builder.AppendLine("- Tutarın hesaba aktarıldığı (needsIban) işlemi bu kanalda açma: IBAN isteme; müşteriye sipariş takip sayfasından (varsa) açabileceğini söyle ya da yetkiliye bırak.");
            builder.AppendLine($"- Fotoğraf isteniyorsa (isPhotoRequired ya da nedenin isPhotoAsked'i) müşteriden ürünün fotoğrafını göndermesini iste; fotoğraf geldikten sonraki cevapta {CreateReturnTool}'a use_sent_photo true ver.");
        }
        builder.AppendLine("- Yalnız siparişin durumunu / kargosunu soran müşteriye kod gönderme: sipariş takip sayfası SAYFALAR'da varsa adresini ver, yoksa yetkiliye bırak.");
    }

    /// <inheritdoc />
    public IEnumerable<OpenAiTool> BuildTools(SocialAssistantTurn turn)
    {
        var (canReturn, canCancel) = (CanReturn(turn), CanCancel(turn));
        if (!canReturn && !canCancel)
            yield break;

        yield return RequestCodeDefinition;
        yield return VerifyCodeDefinition;
        if (canCancel)
            yield return CancelOrderDefinition;
        if (canReturn)
        {
            yield return ReturnFormDefinition;
            yield return ExchangeOptionsDefinition;
            yield return CreateReturnDefinition;
        }
    }

    /// <inheritdoc />
    public async Task<string?> TryExecuteAsync(string name, JsonElement args, SocialAssistantTurn turn, CancellationToken cancellationToken)
    {
        var (canReturn, canCancel) = (CanReturn(turn), CanCancel(turn));
        if (!canReturn && !canCancel)
            return null;

        var orderNumber = StorefrontToolJson.GetString(args, "order_number");
        var isReturn = StorefrontToolJson.GetString(args, "purpose") == "return";
        try
        {
            return name switch
            {
                RequestCodeTool => await RequestCodeAsync(StorefrontToolJson.GetString(args, "phone"), orderNumber, isReturn, turn, cancellationToken),
                VerifyCodeTool => await HandleAsync(StorefrontCodes.ChatActions.VerifyOrderCode, turn, Request(orderNumber, isReturn) with
                {
                    Code = StorefrontToolJson.GetString(args, "code"),
                }, cancellationToken),
                CancelOrderTool when canCancel => await HandleAsync(StorefrontCodes.ChatActions.CancelOrder, turn, Request(orderNumber, false), cancellationToken),
                ReturnFormTool when canReturn => await HandleAsync(StorefrontCodes.ChatActions.StartReturn, turn, Request(orderNumber, true), cancellationToken),
                ExchangeOptionsTool when canReturn => StorefrontToolJson.Serialize(new
                {
                    lines = await orderStatusService.GetReturnVariantsAsync(
                        turn.Widget, turn.Session, orderNumber, StorefrontToolJson.ReadStringArray(args, "line_ids"), cancellationToken),
                }),
                CreateReturnTool when canReturn => await CreateReturnAsync(args, orderNumber, turn, cancellationToken),
                _ => null,
            };
        }
        catch (AppException ex)
        {
            return StorefrontToolJson.Serialize(new { error = ex.Message });
        }
    }

    private bool CanReturn(SocialAssistantTurn turn) => turn.Setting.IsOrderReturnEnabled && returnService.IsEnabled(turn.Widget);

    private bool CanCancel(SocialAssistantTurn turn)
        => turn.Setting.IsOrderCancelEnabled && orderStatusService.IsEnabled(turn.Widget) && turn.Widget.IsOrderCancelEnabled;

    private static StorefrontChatActionRequest Request(string? orderNumber, bool isReturn) => new(
        string.Empty, string.Empty, string.Empty, OrderNumber: orderNumber, IsCancel: !isReturn, IsReturn: isReturn);

    /// <summary>Siparişteki telefona kod; telefon müşterinin WhatsApp numarasıysa doğrulanmış sayılır, sipariş kodsuz döner.</summary>
    private Task<string> RequestCodeAsync(string? phone, string? orderNumber, bool isReturn, SocialAssistantTurn turn, CancellationToken cancellationToken)
    {
        turn.TrustPhone(phone);
        return HandleAsync(StorefrontCodes.ChatActions.RequestOrderCode, turn, Request(orderNumber, isReturn) with { Phone = phone }, cancellationToken);
    }

    /// <summary>Sitedeki kartın düğmesiyle aynı işlem; kartın kendisi veri olarak döner.</summary>
    private async Task<string> HandleAsync(string action, SocialAssistantTurn turn, StorefrontChatActionRequest request, CancellationToken cancellationToken)
    {
        var result = await orderStatusService.HandleAsync(
            action, turn.Widget, turn.Session, request with { Action = action }, new StorefrontClientContext(null, null, null), cancellationToken);
        return StorefrontToolJson.Serialize(new { text = result.Text, card = (object)result.Card, note = TextNote });
    }

    /// <summary>
    /// Talep, müşterinin mesajla verdiği seçimlerle açılır. IBAN isteyen işlem reddedilir (bu kanalda istenmez); fotoğraf, müşterinin
    /// son mesajlarındaki fotoğraftır.
    /// </summary>
    private async Task<string> CreateReturnAsync(JsonElement args, string? orderNumber, SocialAssistantTurn turn, CancellationToken cancellationToken)
    {
        var actionCode = StorefrontToolJson.GetString(args, "action_code");
        if (!string.IsNullOrWhiteSpace(orderNumber) && actionCode is not null)
        {
            var form = await returnService.GetFormAsync(turn.Widget, orderNumber.Trim(), cancellationToken);
            if (form.Card?.Actions.FirstOrDefault(a => a.Code == actionCode) is { NeedsIban: true })
                return StorefrontToolJson.Serialize(new { error = "Bu işlem IBAN istiyor; bu kanalda açılmaz. Müşteriyi sipariş takip sayfasına yönlendir ya da yetkiliye bırak." });
        }

        string[]? photos = null;
        if (args.TryGetProperty("use_sent_photo", out var usePhoto) && usePhoto.ValueKind == JsonValueKind.True)
        {
            if (turn.Request.PhotoJpeg is not { } jpeg)
                return StorefrontToolJson.Serialize(new { error = "Müşterinin gönderdiği fotoğraf yok; ürünün fotoğrafını göndermesini iste." });
            photos = [Convert.ToBase64String(jpeg)];
        }

        var lines = new List<StorefrontReturnLineInput>();
        if (args.TryGetProperty("lines", out var items) && items.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in items.EnumerateArray())
            {
                var quantity = item.TryGetProperty("quantity", out var q) && q.TryGetInt32(out var value) ? value : 1;
                lines.Add(new StorefrontReturnLineInput(
                    StorefrontToolJson.GetString(item, "line_id"),
                    quantity,
                    StorefrontToolJson.GetString(item, "reason_code"),
                    StorefrontToolJson.GetString(item, "variant_id"),
                    photos));
            }
        }

        Guid? cargoId = Guid.TryParse(StorefrontToolJson.GetString(args, "cargo_id"), out var cargo) ? cargo : null;
        var input = new StorefrontReturnInput(lines, actionCode, cargoId, StorefrontToolJson.GetString(args, "note"));
        return await HandleAsync(StorefrontCodes.ChatActions.CreateReturn, turn, Request(orderNumber, true) with { Return = input }, cancellationToken);
    }

    private static OpenAiPropertyDefinition OrderNumberProperty => new() { Type = "string", Description = "Müşterinin yazdığı sipariş numarası." };

    private static OpenAiPropertyDefinition PurposeProperty => new()
    {
        Type = "string",
        Description = "Müşterinin isteği: \"cancel\" (iptal) ya da \"return\" (iade / değişim).",
        Enum = ["cancel", "return"],
    };

    private static readonly OpenAiTool RequestCodeDefinition = new()
    {
        Name = RequestCodeTool,
        Description = "Siparişteki cep telefonuna 6 haneli doğrulama kodu SMS'i gönderir (telefon zaten doğrulandıysa siparişi döner).",
        Parameters = new OpenAiFunctionParameters
        {
            Properties = new Dictionary<string, OpenAiPropertyDefinition>
            {
                ["order_number"] = OrderNumberProperty,
                ["phone"] = new() { Type = "string", Description = "Siparişte yazan, müşterinin yazdığı cep telefonu." },
                ["purpose"] = PurposeProperty,
            },
            Required = ["order_number", "phone", "purpose"],
        },
    };

    private static readonly OpenAiTool VerifyCodeDefinition = new()
    {
        Name = VerifyCodeTool,
        Description = "Müşterinin yazdığı SMS kodunu doğrular; doğruysa siparişi (ürünler, durum, iptal / iade edilebilir mi) döner.",
        Parameters = new OpenAiFunctionParameters
        {
            Properties = new Dictionary<string, OpenAiPropertyDefinition>
            {
                ["code"] = new() { Type = "string", Description = "Müşterinin yazdığı 6 haneli kod." },
                ["order_number"] = OrderNumberProperty,
                ["purpose"] = PurposeProperty,
            },
            Required = ["code", "order_number", "purpose"],
        },
    };

    private static readonly OpenAiTool CancelOrderDefinition = new()
    {
        Name = CancelOrderTool,
        Description = "Doğrulanan telefonun siparişini iptal eder (ya da iptal talebi açar). Yalnız müşteri açıkça onayladıktan sonra kullanılır.",
        Parameters = new OpenAiFunctionParameters
        {
            Properties = new Dictionary<string, OpenAiPropertyDefinition> { ["order_number"] = OrderNumberProperty },
            Required = ["order_number"],
        },
    };

    private static readonly OpenAiTool ReturnFormDefinition = new()
    {
        Name = ReturnFormTool,
        Description = "Siparişin iade / değişim formunu döner: ürünler (line_id, en fazla adet), nedenler, işlemler, kargo firmaları, fotoğraf kuralı; açılamıyorsa nedenleri.",
        Parameters = new OpenAiFunctionParameters
        {
            Properties = new Dictionary<string, OpenAiPropertyDefinition> { ["order_number"] = OrderNumberProperty },
            Required = ["order_number"],
        },
    };

    private static readonly OpenAiTool ExchangeOptionsDefinition = new()
    {
        Name = ExchangeOptionsTool,
        Description = "Değişimde seçilen ürünlerin yerine istenebilecek beden / renkleri (variant_id) döner.",
        Parameters = new OpenAiFunctionParameters
        {
            Properties = new Dictionary<string, OpenAiPropertyDefinition>
            {
                ["order_number"] = OrderNumberProperty,
                ["line_ids"] = new() { Type = "array", Items = new OpenAiPropertyDefinition { Type = "string" }, Description = "Formdaki line_id'ler." },
            },
            Required = ["order_number", "line_ids"],
        },
    };

    private static readonly OpenAiTool CreateReturnDefinition = new()
    {
        Name = CreateReturnTool,
        Description = "İade / değişim talebini açar (Sipariş Takip & İade'ye düşer). Yalnız müşteri seçimlerini onayladıktan sonra kullanılır.",
        Parameters = new OpenAiFunctionParameters
        {
            Properties = new Dictionary<string, OpenAiPropertyDefinition>
            {
                ["order_number"] = OrderNumberProperty,
                ["action_code"] = new() { Type = "string", Description = "Formdaki actions'tan seçilen işlemin code'u." },
                ["lines"] = new()
                {
                    Type = "array",
                    Description = "İade / değiştirilecek ürünler.",
                    Items = new OpenAiPropertyDefinition
                    {
                        Type = "object",
                        Properties = new Dictionary<string, OpenAiPropertyDefinition>
                        {
                            ["line_id"] = new() { Type = "string", Description = "Formdaki line_id." },
                            ["quantity"] = new() { Type = "integer", Description = "Adet (en fazla formdaki maxQuantity)." },
                            ["reason_code"] = new() { Type = "string", Description = "Formdaki reasons'tan seçilen nedenin code'u." },
                            ["variant_id"] = new() { Type = "string", Description = "Değişimde yerine istenen beden / renk (get_exchange_options)." },
                        },
                        Required = ["line_id", "quantity", "reason_code"],
                    },
                },
                ["cargo_id"] = new() { Type = "string", Description = "Formda birden çok kargo firması varsa seçilenin id'si." },
                ["note"] = new() { Type = "string", Description = "Müşterinin eklemek istediği açıklama." },
                ["use_sent_photo"] = new() { Type = "boolean", Description = "Müşterinin son gönderdiği fotoğraf talebe eklensin (fotoğraf isteniyorsa)." },
            },
            Required = ["order_number", "action_code", "lines"],
        },
    };
}
