#nullable enable

using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using Ai.Application.DTOs.KnowledgeBase;

namespace Ai.Persistance.Concretes.Services.AiChatServices;

/// <summary>
/// Sistem talimatının HAFIZA bölümü: firmanın ve soranın önceki sohbetlerden kalan notları ve AI'ın yeni notu ne zaman
/// yazacağı. Kayıtlar sohbetin araçları sunulmasa da (müşteri kaydına bağlı sohbet) verilir; yazma talimatı yalnız araçlar
/// sunulduğunda eklenir.
/// </summary>
internal static class AiChatMemoryPrompt
{
    /// <summary>
    /// Kapsamın kayıtlarına ayrılan en çok uzunluk; sığmayan eski kayıtlar verilmez (kayıtlar son güncellenen önce gelir). Firma
    /// kayıtları ne kadar çok olsa da kişisel kayıtlara yer kalır.
    /// </summary>
    private static readonly IReadOnlyDictionary<string, int> MaxLength = new Dictionary<string, int>
    {
        [AiMemoryScopes.Company] = 16_000,
        [AiMemoryScopes.Personal] = 8_000,
    };

    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");

    private const string WriteInstruction =
        "Sohbette sonraki sohbetlerde işe yarayacak bir bilgi çıkınca (kullanıcının rolü ve sık baktıkları, düzeltmesi ya da onayladığı "
        + "yaklaşım, firmanın kalıcı bilgisi ya da süren işi, bir bilginin nerede bulunduğu) " + AiMemoryChatTool.SaveToolName
        + " ile kaydet; \"hatırla\" denmesini bekleme. Aynı konuda kayıt varsa aynı başlıkla güncelle; kullanıcı vazgeçerse, kayıt "
        + "yanlış ya da eskimiş çıkarsa " + AiMemoryChatTool.ForgetToolName + " ile sil. Tek seferlik istekleri kaydetme.";

    /// <param name="entries">Hafıza kayıtları, son güncellenen önce.</param>
    /// <param name="canWrite">Hafıza araçları bu turda sunuluyor.</param>
    /// <returns>Kayıt yoksa ve yazılamıyorsa null.</returns>
    internal static string? Build(IReadOnlyList<AiMemoryPromptEntry> entries, bool canWrite)
    {
        if (entries.Count == 0 && !canWrite)
            return null;

        var text = new StringBuilder("HAFIZA: Önceki sohbetlerden kalan notlar: kullanıcıların kararları ve tercihleri, kullanıcı ve "
            + "firma hakkında öğrenilenler. Cevaplarken bunlara uy; politikayla ya da Bilgi Bankası talimatıyla çelişirse onlar, kişisel "
            + "tercihle çelişirse firma kaydı geçerlidir. Kullanıcı bu soruda açıkça başka bir şey isterse o soruda isteğine uy. Kayıtlar "
            + "yazıldıkları günün bilgisidir: araçtan gelen güncel veri bir kayıtla çelişirse veriye güven ve bunu kullanıcıya söyle.");
        if (canWrite)
            text.Append(' ').Append(WriteInstruction);

        AppendScope(text, entries, AiMemoryScopes.Company, "Firma hafızası (firmadaki herkes için)");
        AppendScope(text, entries, AiMemoryScopes.Personal, "Kişisel hafıza (yalnız soruyu soran için)");
        if (entries.Count == 0)
            text.Append("\n\nHafızada henüz kayıt yok.");

        return text.ToString();
    }

    private static void AppendScope(StringBuilder text, IReadOnlyList<AiMemoryPromptEntry> entries, string scope, string heading)
    {
        var lines = entries.Where(entry => entry.Scope == scope).Select(Format).ToList();
        if (lines.Count == 0)
            return;

        text.Append("\n\n").Append(heading).Append(':');
        var remaining = MaxLength[scope];
        foreach (var line in lines)
        {
            remaining -= line.Length + 1;
            if (remaining < 0)
                break;
            text.Append('\n').Append(line);
        }
    }

    private static string Format(AiMemoryPromptEntry entry)
    {
        var reason = string.IsNullOrWhiteSpace(entry.Reason) ? string.Empty : $" Neden: {entry.Reason.Trim()}.";
        return $"- {entry.Title.Trim()}: {entry.Content.Trim()}{reason} ({entry.UpdatedDate.ToString("dd.MM.yyyy", Turkish)})";
    }
}
