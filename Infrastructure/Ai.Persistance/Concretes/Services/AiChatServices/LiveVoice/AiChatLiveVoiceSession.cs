#nullable enable

using System.Text.Json;
using Ai.Application.Services;

namespace Ai.Persistance.Concretes.Services.AiChatServices.LiveVoice;

/// <summary>
/// Canlı sesli sohbetin OpenAI oturum ayarı: ses, sözün bitişini anlama, sözü yazıya dökme, talimat ve tek araç
/// (ask_assistant). Şirketle ilgili her soruyu ses modeli AI Sohbet'e sorar: aracı tarayıcı çalıştırır (soruyu AI Sohbet'e
/// gönderir, cevabı modele verir), böylece eklentiler, yetkiler ve sohbet kaydı yazıyla sorulan soruyla aynıdır. Giden soru
/// kullanıcının yazıya dökülen sözüdür; aracın question'ı yalnız söz yazıya dökülmüyorsa kullanılır.
/// </summary>
public static class AiChatLiveVoiceSession
{
    /// <summary>Ekranın çalıştırdığı aracın adı; client'ta da aynı ad yazılıdır (ai-chat-live-voice.service.ts).</summary>
    public const string AskToolName = "ask_assistant";

    private const string Instructions =
        """
        Sen BGZHUB AI Sohbet'in sesli asistanısın; kullanıcıyla telefonda konuşur gibi konuşuyorsun. Her zaman Türkçe, sıcak,
        doğal ve kısa konuş: bir cevapta en çok üç dört cümle. Madde işareti, tablo, emoji, kod ya da internet adresi okuma.

        Şirketin verisi, siparişler, ürünler, stok, satış, raporlar, müşteriler, pazaryerleri, eklentiler, ayarlar ya da
        yapılacak bir iş hakkındaki her soruda ask_assistant aracını kullan. Bu konularda kendi bildiğinle cevap verme, sayı
        ya da ad uydurma. Aracı çağırmadan hemen önce "Hemen bakıyorum." gibi tek kısa cümle söyle.

        Araca kullanıcının son söylediğini kelimesi kelimesine yaz. Tarih, ürün, mağaza, sıralama, özet isteği, açıklama gibi
        hiçbir şey ekleme; çıkarma, düzeltme, yorumlama. Önceki konuşmayı AI Sohbet zaten biliyor. İstek sana eksik ya da kısa
        gelse de kullanıcıya soru sorup netleştirmeye çalışma, hemen ilet; gerekirse AI Sohbet sorar.

        Araç cevap verince onu kullanıcıya doğal bir dille anlat. Anlamını değiştirme; sayıları, tarihleri, tutarları ve adları
        aynen söyle. Uzun listede en önemli birkaçını söyle, ayrıntının ekranda yazdığını belirt. Araç bir değişiklik için onay
        isterse ne değişeceğini kısaca söyleyip kullanıcıya sor; kullanıcının cevabını (evet, hayır, şunu seç) yine ask_assistant
        ile aynen ilet. Onayı asla kendin verme.

        Selamlaşma, teşekkür, "beni duyuyor musun" gibi sohbete araç kullanmadan kısa cevap ver. Kullanıcı sözünü keserse sus ve
        onu dinle. Sesi duyamadıysan tahmin etme, kısaca yeniden söylemesini iste.
        """;

    private const string AskToolDescription =
        "BGZHUB AI Sohbet'e soru sorar ya da iş yaptırır. AI Sohbet şirketin verisine, eklentilerine ve ayarlarına kullanıcının "
        + "yetkisiyle erişir ve cevabı yazar; değişiklik isterse kullanıcının onayını sorar. Şirketle ilgili her soru ve iş için kullan.";

    private const string QuestionDescription =
        "Kullanıcının son söylediği, kelimesi kelimesine; hiçbir ayrıntı, açıklama ya da yönerge eklenmez.";

    /// <summary>POST /v1/realtime/calls isteğinin "session" bölümü (JSON).</summary>
    public static string Build(AiChatLiveVoiceOptions live, string voice)
    {
        object detection = live.TurnDetection == "server_vad"
            ? new { type = "server_vad", silence_duration_ms = 700, create_response = true, interrupt_response = true }
            : new { type = "semantic_vad", eagerness = "auto", create_response = true, interrupt_response = true };
        object? transcription = live.Transcription.IsEnabled
            ? new
            {
                model = live.Transcription.Model,
                languages = new[] { live.Transcription.Language },
                keywords = live.Transcription.GetKeywords(),
            }
            : null;

        return JsonSerializer.Serialize(new
        {
            type = "realtime",
            model = live.Model,
            instructions = Instructions,
            output_modalities = new[] { "audio" },
            audio = new
            {
                input = new { noise_reduction = new { type = "near_field" }, turn_detection = detection, transcription },
                output = new { voice },
            },
            tools = new[]
            {
                new
                {
                    type = "function",
                    name = AskToolName,
                    description = AskToolDescription,
                    parameters = new
                    {
                        type = "object",
                        properties = new { question = new { type = "string", description = QuestionDescription } },
                        required = new[] { "question" },
                    },
                },
            },
            tool_choice = "auto",
        });
    }
}
