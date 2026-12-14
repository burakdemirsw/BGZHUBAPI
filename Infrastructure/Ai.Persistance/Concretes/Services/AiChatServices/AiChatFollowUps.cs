using System;
using System.Collections.Generic;
using System.Linq;

namespace Ai.Persistance.Concretes.Services.AiChatServices;
/// <summary>
/// Cevabın altındaki tıklanabilir devam soruları: model onları cevabın son satırına işaretle yazar, satır metinden ayrılıp
/// ekrana düğme olarak gider. Ayrı bir model çağrısı yapılmaz.
/// </summary>
internal static class AiChatFollowUps
{
    private const string Marker = "[[DEVAM]]";
    private const int MaxQuestions = 3;
    private const int MaxQuestionLength = 90;

    private static readonly char[] Separators = ['|', '\n', '\r'];
    private static readonly char[] Decorations = [' ', '\t', '-', '•', '*', '`', '"', '“', '”'];

    internal const string Instruction =
        "DEVAM SORULARI: Cevabının en sonuna, yeni bir satıra, kullanıcının bundan sonra sorabileceği 2-3 kısa soruyu tam olarak şu biçimde ekle:\n" +
        Marker + " soru | soru | soru\n" +
        "- Kullanıcının ağzından yaz, en fazla 8 kelime (ör. \"Kanala göre ayır\", \"Geçen ayla karşılaştır\").\n" +
        "- Yalnız sana verilen araçlarla cevaplayabileceğin, bu cevapta olmayan bilgi isteklerini yaz; kayıt değiştiren, mail gönderen ya da onay veren cümle yazma.\n" +
        "- Kullanıcıya soru soruyorsan, onay istiyorsan ya da istediği bilgiyi veremediysen bu satırı yazma.\n" +
        "- Satır ekranda düğmeye dönüşür; cevabın içinde ondan söz etme.";

    /// <summary>Cevabı metnine ve devam sorularına ayırır; işaret yoksa metin olduğu gibi döner, soru listesi boştur.</summary>
    internal static AiChatAnswer Split(string? response)
    {
        var markerIndex = response?.IndexOf(Marker, StringComparison.OrdinalIgnoreCase) ?? -1;
        if (markerIndex < 0)
            return new AiChatAnswer(response, []);

        var questions = response![(markerIndex + Marker.Length)..]
            .Split(Separators, StringSplitOptions.RemoveEmptyEntries)
            .Select(question => question.Replace(Marker, string.Empty, StringComparison.OrdinalIgnoreCase).Trim(Decorations))
            .Where(question => question.Length is > 2 and <= MaxQuestionLength)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(MaxQuestions)
            .ToList();

        // İşaret kalın yazı ya da kod biçiminde yazılmış olabilir; açılış işaretleri metnin sonunda kalmasın
        return new AiChatAnswer(response[..markerIndex].TrimEnd(' ', '\t', '\r', '\n', '*', '`'), questions);
    }
}

/// <param name="Text">Ekranda gösterilen ve saklanan cevap.</param>
/// <param name="FollowUpQuestions">Cevabın altında düğme olan sorular; yoksa boş.</param>
internal sealed record AiChatAnswer(string? Text, List<string> FollowUpQuestions);
