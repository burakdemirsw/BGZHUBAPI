#nullable enable

using System;
using System.Linq;
using System.Text.RegularExpressions;

namespace Ai.Persistance.Concretes.Services.AiChatServices;

/// <summary>
/// AI Sohbet'in <c>@</c> listesindeki "BGZHUB" satırı: eklenti değildir, uygulamaların işlerini (<see cref="AppActionChatTool"/>)
/// gösterir. Araçlar seçilmeden de her soruda açıktır; seçilince modele sorunun uygulamalarla ilgili olduğu söylenir. Etiket
/// client'taki <c>utils/ai-chat-apps-mention</c> ile aynıdır.
/// </summary>
internal static class AiChatAppsMention
{
    internal const string Mention = "@bgzhub";

    // E-posta adresindeki @ etiket değildir (AiChatExtensionResolver ile aynı kural)
    private static readonly Regex MentionRegex = new(@"(?<![\w.+-])@[a-zA-Z0-9_]+", RegexOptions.CultureInvariant | RegexOptions.Compiled);

    private const string SelectedInstruction =
        "BGZHUB SEÇİLDİ: Kullanıcı bu soruda " + Mention + " ile BGZHUB'ı seçti; soru BGZHUB'daki uygulamaların (Akıllı Uyarılar, "
        + "E-Ticaret SMS, Sipariş Takip & İade, Soru & Cevap Merkezi, Sohbetler, Web Sitesi AI Asistanı, Hazır Cevaplar, Bilgi Bankası, "
        + "Bildirimler, Eklentiler, RAFTAKİP (WMS), abonelik, AI kullanımı) ayarları, kayıtları ya da sayıları hakkındadır. Önce "
        + AppActionChatTool.ListToolName + "'ı çağır (uygulama belliyse adıyla); veri kaynağını (pazaryeri, site, ERP) yalnız soru "
        + "açıkça gerektirirse aç. Kullanıcı yalnız neler yapabileceğini sorarsa işleri kendi cümlelerinle, uygulamaya göre say.";

    private const string UnavailableInstruction =
        "BGZHUB SEÇİLDİ: Kullanıcı " + Mention + " ile BGZHUB'ı seçti ama bu sohbette uygulamaların ayarları ve kayıtları açılmaz "
        + "(müşteri kaydına bağlı sohbet yalnız okur). Bunu kullanıcıya söyle; işi uygulamanın ekranından ya da AI Sohbet'te yeni "
        + "bir sohbetten yapabileceğini belirt.";

    /// <summary>Mesajda BGZHUB etiketi var mı (seçilenler mesajın başına yazılır, cümle içinde yazılan da sayılır).</summary>
    internal static bool IsMentioned(string? message)
        => !string.IsNullOrWhiteSpace(message)
            && MentionRegex.Matches(message).Any(match => Mention.Equals(match.Value, StringComparison.OrdinalIgnoreCase));

    /// <param name="isAvailable">Uygulama işleri bu soruda sunuluyor (soran biliniyor, sohbet yalnız okumuyor).</param>
    internal static string BuildInstruction(bool isAvailable) => isAvailable ? SelectedInstruction : UnavailableInstruction;
}
