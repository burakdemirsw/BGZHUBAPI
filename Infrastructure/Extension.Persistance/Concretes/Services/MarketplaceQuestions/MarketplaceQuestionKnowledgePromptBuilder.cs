using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json;

namespace Extension.Persistance.Concretes.Services.MarketplaceQuestions;

/// <summary>Bilgi kaynağı önerisi için incelenen cevap: aynı metinli cevaplar tek satırda toplanır.</summary>
/// <param name="ProductCode">Sorunun ürün kodu.</param>
/// <param name="Question">Örnek soru.</param>
/// <param name="Answer">Mağazanın cevabı.</param>
/// <param name="Count">Bu cevabın kaç soruda verildiği.</param>
public sealed record MarketplaceQuestionKnowledgeSample(string? ProductCode, string Question, string Answer, int Count);

/// <summary>AI'ın önerdiği bilgi kaynağı (doğrulanmamış).</summary>
public sealed record MarketplaceQuestionKnowledgeSuggestion(string Title, string Content, string Category, string? ProductCode);

/// <summary>
/// Geçmiş soru-cevaplardan mağaza bilgisi çıkaran AI'ın talimatı, mesajı ve çıktı çözümü. Saf fonksiyonlardır;
/// veri erişimi ve doğrulama MarketplaceQuestionKnowledgeSourceService'tedir.
/// </summary>
public static class MarketplaceQuestionKnowledgePromptBuilder
{
    public const string Instructions = """
        Bir e-ticaret mağazasının pazaryerindeki müşteri sorularına verdiği cevapları inceleyip mağazanın bilgi
        kaynaklarını çıkarıyorsun. Bu kaynaklar daha sonra müşteri sorularını cevaplayan bir AI'a verilecek.

        Kurallar:
        - Yalnızca cevaplarda açıkça ve tutarlı biçimde söylenen bilgileri çıkar: kargo süresi ve firmaları, iade /
          değişim koşulları, beden ve ölçü kuralları (manken ölçüleri, bedenler arası fark, kalıp), ürün özellikleri
          (kumaş, astar, boy), kampanya / fiyat politikası, genel kurallar (hediye paketi, fatura, yurt dışı).
        - Tahmin etme, genelleme yapma. Cevaplar birbiriyle çelişiyorsa o bilgiyi yazma.
        - Müşteri adı, sipariş numarası, telefon, adres, e-posta gibi kişisel ya da tek siparişe özel bilgi yazma.
        - "Bilgi paylaşılmamaktadır", "müşteri hizmetlerine yazın" gibi bilgi içermeyen kalıp cevaplardan kaynak çıkarma.
        - Mesajdaki MEVCUT KAYNAKLAR içinde zaten olan bilgiyi tekrar yazma.
        - Bilgi tek bir ürüne özelse productCode alanına o ürünün kodunu yaz (yalnız mesajdaki kodlardan); mağazanın
          tümü için geçerliyse null bırak.
        - Her kaynak tek bir konuyu anlatsın; başlık en fazla 80, içerik en fazla 500 karakter olsun. Türkçe yaz.
        - En fazla 25 kaynak çıkar; önemli ve sık sorulanlar önce.
        - category şunlardan biri: shipping (kargo), return (iade / değişim), size (beden / ölçü), product (ürün
          özelliği), campaign (kampanya / fiyat), general (genel).

        Çıktı yalnızca şu JSON olsun, başka metin yazma:
        {"items": [{"title": "...", "content": "...", "category": "shipping", "productCode": null}]}
        """;

    /// <summary>Mevcut bilgi kaynakları ve incelenecek cevaplardan tek kullanıcı mesajı kurar.</summary>
    public static string BuildMessage(IReadOnlyList<string> existing, IReadOnlyList<MarketplaceQuestionKnowledgeSample> samples)
    {
        var text = new StringBuilder();
        text.AppendLine("MEVCUT KAYNAKLAR:");
        if (existing.Count == 0)
            text.AppendLine("(yok)");
        foreach (var item in existing)
            text.AppendLine($"- {item}");

        text.AppendLine();
        text.AppendLine("MAĞAZANIN CEVAPLARI (ürün kodu | kaç kez | örnek soru → cevap):");
        foreach (var s in samples)
            text.AppendLine($"- {s.ProductCode ?? "-"} | {s.Count} | {OneLine(s.Question)} → {OneLine(s.Answer)}");

        return text.ToString().TrimEnd();
    }

    /// <summary>Model çıktısındaki JSON'u çözer; çözülemezse boş liste döner.</summary>
    public static IReadOnlyList<MarketplaceQuestionKnowledgeSuggestion> Parse(string raw)
    {
        var start = raw.IndexOf('{');
        var end = raw.LastIndexOf('}');
        if (start < 0 || end <= start)
            return [];

        try
        {
            using var doc = JsonDocument.Parse(raw[start..(end + 1)]);
            if (!doc.RootElement.TryGetProperty("items", out var items) || items.ValueKind != JsonValueKind.Array)
                return [];

            var result = new List<MarketplaceQuestionKnowledgeSuggestion>();
            foreach (var item in items.EnumerateArray())
            {
                if (item.ValueKind != JsonValueKind.Object)
                    continue;
                var title = Read(item, "title");
                var content = Read(item, "content");
                if (string.IsNullOrWhiteSpace(title) || string.IsNullOrWhiteSpace(content))
                    continue;
                result.Add(new MarketplaceQuestionKnowledgeSuggestion(title.Trim(), content.Trim(), Read(item, "category")?.Trim().ToLowerInvariant() ?? "", Read(item, "productCode")?.Trim()));
            }
            return result;
        }
        catch (JsonException)
        {
            return [];
        }
    }

    private static string? Read(JsonElement item, string name) =>
        item.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static string OneLine(string value)
    {
        var line = string.Join(' ', value.Split(['\r', '\n', '\t'], StringSplitOptions.RemoveEmptyEntries)).Trim();
        return line.Length <= 400 ? line : line[..400] + "…";
    }
}
