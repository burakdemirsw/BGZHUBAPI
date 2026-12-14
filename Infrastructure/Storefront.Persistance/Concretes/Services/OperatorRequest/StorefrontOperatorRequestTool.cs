using System;
using System.Collections.Generic;
using System.Text;
using Ai.Application.Services;
using Storefront.Domain.Entities;

namespace Storefront.Persistance.Concretes.Services.OperatorRequest;

/// <summary>Asistanın yetkiliye bildirme aracı: tanımı ve talimattaki kuralları.</summary>
internal static class StorefrontOperatorRequestTool
{
    public const string Name = "notify_operator";

    public static readonly OpenAiTool Definition = new()
    {
        Name = Name,
        Description = "Çözemediğin konuda mağazanın yetkilisine bildirir; yetkili cevabını bu sohbete yazar. is_confirmed=false iken bildirmez, ziyaretçiye onay düğmeli kart gösterir.",
        Parameters = new OpenAiFunctionParameters
        {
            Properties = new Dictionary<string, OpenAiPropertyDefinition>
            {
                ["reason"] = new() { Type = "string", Description = "Ziyaretçinin sorunu ve ne istediği, yetkilinin sohbeti okumadan anlayacağı tek cümle (örn. \"İade talebinden vazgeçmek istiyor; telefon ve WhatsApp'tan ulaşamamış\"). Ad, telefon, adres yazma." },
                ["is_confirmed"] = new() { Type = "boolean", Description = "Ziyaretçi bildirilmesini onayladıysa ya da yetkiliyle görüşmeyi kendisi istediyse true; onayını soracaksan false." },
            },
            Required = ["reason", "is_confirmed"],
        },
    };

    /// <summary>Talimatın "YETKİLİYE BİLDİRME" bölümü; istek açıksa asistan yeniden sormaz, bekleyen ziyaretçi için hatırlatır.</summary>
    public static void AppendRules(StringBuilder builder, StorefrontChatSession session, DateTime utcNow)
    {
        builder.AppendLine();
        builder.AppendLine("YETKİLİYE BİLDİRME");
        builder.AppendLine($"- {Name} aracıyla mağazanın yetkilisine haber verebilirsin; yetkili cevabını bu sohbete yazar. \"Ekibe ulaşamıyorum\", \"iletemiyorum\", \"bildiremem\" deme.");
        builder.AppendLine("- Bildirdiğini yalnız araç \"sent\", \"reminded\" ya da \"already_notified\" döndürünce söyle ve cevabın buraya yazılacağını belirt; ne zaman yazılacağına söz verme.");

        if (session.OperatorRequestedDate is { } requested)
        {
            var topic = session.OperatorRequestReason is { } reason ? $" (konu: {reason})" : null;
            builder.AppendLine($"- Bu sohbet {ElapsedText(utcNow - requested)} önce yetkiliye bildirildi{topic}, henüz cevap yazılmadı. Bildireyim mi diye yeniden sorma. Ziyaretçi beklediğini ya da cevap gelmediğini söylerse {Name} aracını is_confirmed=true ile çağır: gerekiyorsa yetkiliye hatırlatılır. Başka sorularını cevaplamayı sürdür.");
            return;
        }

        builder.AppendLine($"- Ziyaretçinin sorununu çözemiyorsan bildiğini kısaca söyle, aynı cevapta \"Yetkiliye bildireyim mi?\" diye sor ve {Name} aracını is_confirmed=false ile çağır. Çözülmemiş sayılan durumlar: sohbetten yapılamayan işlem (iadeden vazgeçme, sipariş değişikliği, para iadesi vb.), şikâyet, mağazaya ulaşamama, cevabı araçlarda ve mağaza bilgilerinde olmayan soru, çözülmeden yeniden sorulan konu.");
        builder.AppendLine("- İşlemin kartı, düğmesi ya da yönlendirme sayfası varsa önce onu göster; ziyaretçi oradan yapamadığını söylerse bildirmeyi sor. Cevaplayabildiğin sorularda (ürün, beden, fiyat, stok) bildirmeyi önerme.");
        builder.AppendLine("- Ziyaretçi \"evet\", \"bildir\" gibi onay verirse ya da kendisi yetkiliyle, temsilciyle veya gerçek bir kişiyle görüşmek isterse yeniden sormadan is_confirmed=true ile çağır. Onay vermediyse bildirme; istemediyse aynı konuda yeniden sorma.");
        builder.AppendLine("- Politikalarda, kurallarda ve mağaza bilgilerinde \"müşteri hizmetlerine yönlendir\" ya da \"mağazaya yönlendir\" denen yerlerde de bu aracı kullan; telefon, WhatsApp gibi iletişim bilgisini ayrıca söyleyebilirsin. Ziyaretçi o kanallardan ulaşamadığını söylediyse aynı kanalları yeniden önerme, bildirmeyi sor.");
    }

    private static string ElapsedText(TimeSpan elapsed)
        => elapsed.TotalHours >= 24 ? $"{(int)elapsed.TotalDays} gün"
            : elapsed.TotalMinutes >= 60 ? $"{(int)elapsed.TotalHours} saat"
            : $"{Math.Max(1, (int)elapsed.TotalMinutes)} dakika";
}
