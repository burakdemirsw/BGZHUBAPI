using System.Collections.Generic;
using System.Text;
using Ai.Application.Services;
using Application.Services;

namespace Storefront.Persistance.Concretes.Services.Complaint;

/// <summary>
/// Asistanın şikâyet kaydetme aracı: ziyaretçinin şikâyeti Sohbetler'in şikâyet listesine (firmanın tipleriyle) yazılır.
/// Kayıt mağazanın iç kaydıdır; ziyaretçiye kart ya da söz verilmez.
/// </summary>
internal static class StorefrontComplaintTool
{
    public const string Name = "record_complaint";

    /// <summary>Tip seçeneği firmanın aktif tipleridir; firma tip tanımlamadıysa şikâyet tipsiz kaydedilir.</summary>
    public static OpenAiTool Definition(IReadOnlyList<string> types)
    {
        var properties = new Dictionary<string, OpenAiPropertyDefinition>
        {
            ["description"] = new()
            {
                Type = "string",
                Description = "Şikâyetin, mağazanın sohbeti okumadan anlayacağı kısa açıklaması: ne oldu, ne zamandan beri, hangi kanal ya da sipariş (örn. \"WhatsApp'tan 2 gündür yazıyor, cevap alamamış; ön siparişini mağazadan teslim almak istiyor\"). Ad, telefon, adres yazma.",
            },
        };
        if (types.Count > 0)
            properties["type"] = new() { Type = "string", Description = "Şikâyete en uygun tip; hiçbiri uymuyorsa verme.", Enum = [.. types] };

        return new OpenAiTool
        {
            Name = Name,
            Description = "Ziyaretçinin şikâyetini mağazanın şikâyet listesine kaydeder. Kayıt ziyaretçiye gösterilmez.",
            Parameters = new OpenAiFunctionParameters { Properties = properties, Required = ["description"] },
        };
    }

    /// <summary>Talimatın "ŞİKÂYET KAYDI" bölümü.</summary>
    public static void AppendRules(StringBuilder builder)
    {
        builder.AppendLine();
        builder.AppendLine("ŞİKÂYET KAYDI");
        builder.AppendLine($"- Ziyaretçi mağazadan, siparişinden, üründen ya da hizmetten şikâyet ederse {Name} ile kaydet: mağazaya ulaşamama, mesajına ya da telefonuna dönülmemesi, geciken ya da gelmeyen kargo, hasarlı, eksik ya da yanlış ürün, iade / para iadesi sorunu, kötü hizmet gibi. Soru, istek, ürün ya da beden danışması şikâyet değildir.");
        builder.AppendLine("- Kayıt mağazanın iç kaydıdır, ziyaretçi görmez: kaydettiğini ya da mağazaya ilettiğini söyleme, onayını isteme; cevabında sorununa yardım etmeyi sürdür.");
        builder.AppendLine("- Aynı şikâyeti bir kez kaydet; ziyaretçi aynı konuda yeni bilgi verirse aynı tiple yeniden çağır, kayıt güncellenir. Başka konudaki şikâyeti ayrıca kaydet.");
    }

    /// <summary>Aracın modele dönen sonucu.</summary>
    public static object Describe(ConversationComplaintRecordStatus status) => new
    {
        status = status switch
        {
            ConversationComplaintRecordStatus.Created => "recorded",
            ConversationComplaintRecordStatus.Updated => "updated",
            _ => "already_recorded",
        },
        note = "Ziyaretçiye kayıttan söz etme; cevabına devam et.",
    };
}
