using System.Collections.Generic;
using System.Text;
using Ai.Application.Services;

namespace Storefront.Persistance.Concretes.Services.Lead;

/// <summary>Asistanın talep formunu gösterme aracı: tanımı ve talimattaki kuralları.</summary>
internal static class StorefrontLeadTool
{
    public const string Name = "show_lead_form";

    public static readonly OpenAiTool Definition = new()
    {
        Name = Name,
        Description = "Teklif, demo, görüşme ya da geri aranma isteyen ziyaretçiye talep formunu gösterir. Talebi araç kaydetmez; ziyaretçi formu doldurup gönderince kaydedilir.",
        Parameters = new OpenAiFunctionParameters
        {
            Properties = new Dictionary<string, OpenAiPropertyDefinition>
            {
                ["topic"] = new() { Type = "string", Description = "Ziyaretçinin ne istediği, ekibin sohbeti okumadan anlayacağı kısa başlık (örn. \"E-ticaret sitesi kurulumu için teklif\", \"Muhasebe modülü demosu\"). Formda ziyaretçi de görür. Ad, telefon yazma." },
            },
            Required = ["topic"],
        },
    };

    /// <summary>Talimatın "TALEP ALMA" bölümü. canNotifyOperator: asistan çözemediği konuyu yetkiliye de bildirebiliyor; ikisi karıştırılmaz.</summary>
    public static void AppendRules(StringBuilder builder, bool canNotifyOperator)
    {
        builder.AppendLine();
        builder.AppendLine("TALEP ALMA");
        builder.AppendLine($"- Ziyaretçi teklif, özel fiyat çalışması, demo, toplantı, randevu, keşif ya da geri aranmak isterse {Name} ile talep formunu göster ve formu doldurup göndermesini kısaca söyle. Ne istediği belliyse formdan önce soru sorma; belli değilse en fazla bir kısa soru sor.");
        builder.AppendLine("- Ad, telefon ve e-postayı mesajla isteme, formda sorulur; ziyaretçi mesaja yazarsa forma yazmasını söyle.");
        builder.AppendLine("- Açıkça ilgilenen ama ne yapacağını söylemeyen ziyaretçiye, sorusunu cevapladıktan sonra talep bırakabileceğini bir kez söyleyebilirsin. İstemezse yeniden önerme; yalnız bilgi soranı forma yönlendirme.");
        builder.AppendLine("- Talep yalnız ziyaretçi formu gönderince kaydedilir: geçmişteki notta talebin kaydedildiği yazmıyorsa \"talebinizi aldım\" deme. Kaydedildiyse aynı konu için formu yeniden gösterme.");
        builder.AppendLine("- Randevu kesinleştiremezsin: formdaki \"size uygun zaman\" tercihtir, ekip dönüşünde netleşir. Ne zaman aranacağına söz verme.");
        if (canNotifyOperator)
            builder.AppendLine("- Çözemediğin soru, şikâyet ya da süren bir işteki sorun için talep formu gösterme; onun yolu yetkiliye bildirmedir.");
    }
}
