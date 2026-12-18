using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.Services;
using Domain.Exceptions;
using Storefront.Application.Services;
using Storefront.Persistance.Concretes.Services.Chat;

namespace Storefront.Persistance.Concretes.Services.SocialAssistant;

/// <summary>
/// Satışa yardım eden araçlar: "Ne Zaman Gelir?" (tahmini teslim, mağazanın Web Sitesi AI Asistanı'na yazdığı sürelerden) ve
/// birlikte alınan ürünler (sitenin siparişlerinden çıkarılan eşleşmeler). Sonuç metin ve görselli kartla verilir; formu yoktur.
/// </summary>
internal sealed class SocialAssistantSalesTools(
    IStorefrontDeliveryEstimateService deliveryEstimateService,
    IStorefrontProductPairService productPairService) : ISocialAssistantTools
{
    private const string EstimateDeliveryTool = "estimate_delivery_date";
    private const string SuggestPairsTool = "suggest_paired_products";
    /// <summary>Birlikte alınanlardan bir cevapta gösterilecek en fazla ürün.</summary>
    private const int MaxPairCards = 3;

    /// <inheritdoc />
    public Task PrepareAsync(SocialAssistantTurn turn, CancellationToken cancellationToken) => Task.CompletedTask;

    /// <inheritdoc />
    public void AppendRules(StringBuilder builder, SocialAssistantTurn turn)
    {
        var canEstimate = CanEstimate(turn);
        var canPair = CanPair(turn);
        if (!canEstimate && !canPair)
            return;

        builder.AppendLine();
        builder.AppendLine("SATIŞ ARAÇLARI");
        if (canEstimate)
        {
            builder.AppendLine($"- Müşteri siparişin / ürünün ne zaman geleceğini, kargonun kaç günde ulaşacağını sorarsa ilini bilmiyorsan sor, sonra {EstimateDeliveryTool} ile hesapla. Araçtaki range_text'i \"bugün sipariş verirseniz tahminen ...\" diye söyle; varsa note'u da ekle. Kesin tarih sözü verme, stokta olmayan ürüne tarih verme.");
            builder.AppendLine("- Tahmin verilmiş siparişin kargosunu sorana değil, henüz sipariş vermemiş müşteriye verilir; verilmiş siparişin durumu için sipariş yolunu izle.");
        }
        if (canPair)
            builder.AppendLine($"- Müşteri bir ürünü almaya karar verdiğinde ya da ürünü beğendiğini söylediğinde bir kez {SuggestPairsTool} ile o ürünle birlikte alınanları bul; varsa \"bununla birlikte bunlar da çok tercih ediliyor\" diye kısaca öner (kartlar kendiliğinden gider). Her mesajda önerme; müşteri istemezse yeniden önerme.");
    }

    /// <inheritdoc />
    public IEnumerable<OpenAiTool> BuildTools(SocialAssistantTurn turn)
    {
        if (CanEstimate(turn))
            yield return EstimateDeliveryDefinition;
        if (CanPair(turn))
            yield return SuggestPairsDefinition;
    }

    /// <inheritdoc />
    public async Task<string?> TryExecuteAsync(string name, JsonElement args, SocialAssistantTurn turn, CancellationToken cancellationToken)
        => name switch
        {
            EstimateDeliveryTool when CanEstimate(turn) => Estimate(StorefrontToolJson.GetString(args, "city"), turn),
            SuggestPairsTool when CanPair(turn) => await SuggestPairsAsync(StorefrontToolJson.GetString(args, "product_id"), turn, cancellationToken),
            _ => null,
        };

    private bool CanEstimate(SocialAssistantTurn turn) => turn.HasProducts && deliveryEstimateService.IsEnabled(turn.Widget);

    private static bool CanPair(SocialAssistantTurn turn)
        => turn.HasProducts && turn.Widget is { IsProductPairingEnabled: true, ProductPairsDate: not null };

    private string Estimate(string? city, SocialAssistantTurn turn)
    {
        if (string.IsNullOrWhiteSpace(city))
            return StorefrontToolJson.Serialize(new { error = "İl yazılmadı; müşteriye hangi ilde olduğunu sor." });

        try
        {
            return deliveryEstimateService.Estimate(turn.Widget, city) is { } estimate
                ? StorefrontToolJson.Serialize(new
                {
                    city = estimate.City,
                    earliest = estimate.EarliestDate.ToString("yyyy-MM-dd"),
                    latest = estimate.LatestDate.ToString("yyyy-MM-dd"),
                    range_text = estimate.RangeText,
                    note = estimate.OccasionNote,
                })
                : StorefrontToolJson.Serialize(new { error = "İl bulunamadı; Türkiye'deki ilin adını sor (örn. İzmir)." });
        }
        catch (AppException ex)
        {
            return StorefrontToolJson.Serialize(new { error = ex.Message });
        }
    }

    /// <summary>Birlikte alınan, satışta ve stoktaki ürünler kanalın görselli kartlarıyla gösterilir; gösterilmiş ürün tekrarlanmaz.</summary>
    private async Task<string> SuggestPairsAsync(string? productId, SocialAssistantTurn turn, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(productId))
            return StorefrontToolJson.Serialize(new { error = "product_id boş olamaz." });

        var room = Math.Min(MaxPairCards, turn.Request.Channel.MaxCards - turn.Cards.Count);
        var cards = (await productPairService.SuggestAsync(turn.Widget, turn.Request.Thread.ConversationId, productId.Trim(), cancellationToken))
            .Where(c => !turn.ShownProductIds.Contains(c.ProductId) && c.IsInStock)
            .Take(Math.Max(room, 0))
            .ToList();
        if (cards.Count == 0)
            return StorefrontToolJson.Serialize(new { shown = Array.Empty<object>(), note = "Birlikte alınan ürün bulunamadı; öneride bulunma." });

        foreach (var card in cards)
        {
            turn.ShownProductIds.Add(card.ProductId);
            turn.Cards.Add(SocialAssistantCards.From(card, turn));
        }
        return StorefrontToolJson.Serialize(new { shown = cards.Select(c => new { product_id = c.ProductId, name = c.Name, price = c.Price, currency = c.CurrencyCode }) });
    }

    private static readonly OpenAiTool EstimateDeliveryDefinition = new()
    {
        Name = EstimateDeliveryTool,
        Description = "Bugün verilen siparişin müşterinin iline tahmini teslim tarihini (en erken - en geç) hesaplar.",
        Parameters = new OpenAiFunctionParameters
        {
            Properties = new Dictionary<string, OpenAiPropertyDefinition>
            {
                ["city"] = new() { Type = "string", Description = "Müşterinin ili (örn. \"İzmir\")." },
            },
            Required = ["city"],
        },
    };

    private static readonly OpenAiTool SuggestPairsDefinition = new()
    {
        Name = SuggestPairsTool,
        Description = "Ürünle birlikte en çok alınan, stoktaki ürünleri bulur ve görselli kart olarak gönderir (en fazla 3).",
        Parameters = new OpenAiFunctionParameters
        {
            Properties = new Dictionary<string, OpenAiPropertyDefinition>
            {
                ["product_id"] = new() { Type = "string", Description = "Müşterinin almak istediği / beğendiği ürünün kimliği (araçlardan gelen product_id)." },
            },
            Required = ["product_id"],
        },
    };
}
