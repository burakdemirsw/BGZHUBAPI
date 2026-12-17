using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using Ai.Application.DTOs.KnowledgeBase;
using Ai.Application.Services;
using Storefront.Persistance.Concretes.Services.Common;

namespace Storefront.Persistance.Concretes.Services.Chat;

/// <summary>
/// Bilgi Bankası'nda arama: talimata sığmayan bilgiler (StorefrontKnowledgePrompt.Overflow) asistana yalnız başlıklarıyla,
/// numaralı konu listesi olarak verilir; içeriğini asistan bu araçla konu numarasından ya da kelimeyle okur. Arama sunucuda
/// kelime eşleşmesiyle yapılır, ayrıca AI'a gitmez. Böylece Bilgi Bankası büyüdükçe bilgi kaybolmaz, her cevapta yalnız
/// gereken kısım okunur.
/// </summary>
internal static class StorefrontKnowledgeSearchTool
{
    public const string Name = "read_knowledge";

    private const int MaxResults = 4;
    /// <summary>Aracın döndürdüğü bilgi metninin toplamı; sığmayan kaydın metni kısaltılır.</summary>
    private const int MaxOutputLength = 12_000;
    /// <summary>Talimattaki konu listesinin uzunluğu; aşılınca kalan konular yalnız kelimeyle aranır.</summary>
    private const int MaxTopicListLength = 6_000;
    private const int MaxListedTitleLength = 100;
    private const int MinTermLength = 3;
    private const int MaxTerms = 8;
    /// <summary>Türkçe ekler aramayı bozmasın: kelimenin ilk bu kadar harfi eşleşmeye yeter ("kurulumu" → "kurul").</summary>
    private const int StemLength = 5;
    /// <summary>Başlıkta geçen kelime metinde geçenden çok sayılır.</summary>
    private const int TitleWeight = 3;

    /// <summary>Soru kalıbı kelimeleri; aramada sayılmaz (StorefrontSearchText.Normalize biçiminde).</summary>
    private static readonly HashSet<string> StopWords = new(StringComparer.Ordinal)
    {
        "ve", "ile", "icin", "bir", "bu", "su", "ne", "neler", "nedir", "nasil", "hangi", "kadar", "var", "yok", "mi", "mu",
        "olan", "olarak", "gibi", "daha", "cok", "sizin", "sizde", "sizler", "bana", "beni", "hakkinda", "bilgi", "the", "and",
    };

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public static readonly OpenAiTool Definition = new()
    {
        Name = Name,
        Description = "Bilgi Bankası'nın talimatta içeriği verilmeyen konularını okur: konu listesindeki numarayla ya da aranacak kelimelerle.",
        Parameters = new OpenAiFunctionParameters
        {
            Properties = new Dictionary<string, OpenAiPropertyDefinition>
            {
                ["topics"] = new()
                {
                    Type = "array",
                    Description = $"Okunacak konuların numaraları (BİLGİ BANKASININ DİĞER KONULARI listesinden, en çok {MaxResults}).",
                    Items = new OpenAiPropertyDefinition { Type = "integer" },
                },
                ["query"] = new() { Type = "string", Description = "Konu listede görünmüyorsa aranacak kelimeler (örn. \"kurulum süresi\", \"kurumsal paket fiyatı\")." },
            },
        },
    };

    /// <summary>Talimatın sonundaki konu listesi; heading: bilgilerin talimattaki başlığı (MAĞAZA BİLGİLERİ / FİRMA BİLGİLERİ).</summary>
    public static void AppendTopics(StringBuilder builder, IReadOnlyList<KnowledgeBasePromptEntry> overflow, string heading)
    {
        builder.AppendLine();
        builder.AppendLine("BİLGİ BANKASININ DİĞER KONULARI");
        builder.AppendLine($"- Aşağıdaki konuların bilgisi yukarıda verilmedi. Ziyaretçinin sorusu bu konulardan birindeyse ya da cevabını {heading} bölümünde bulamazsan, cevaplamadan önce {Name} ile oku (konu numarasıyla ya da aranacak kelimelerle). Okumadan bu bilgiye sahip olmadığını söyleme. Okuduğun bilgiyi {heading} bölümündeki bilgi gibi kullan; konu numaralarını ziyaretçiye yazma.");

        var length = 0;
        for (var i = 0; i < overflow.Count; i++)
        {
            var line = $"{i + 1}. {StorefrontAiJson.OneLine(overflow[i].Title, MaxListedTitleLength)}";
            if (length + line.Length > MaxTopicListLength)
            {
                builder.AppendLine($"- Listede adı yazmayan {overflow.Count - i} konu daha var; onları aranacak kelimelerle bul.");
                return;
            }
            builder.AppendLine(line);
            length += line.Length;
        }
    }

    /// <summary>İstenen konular önce, sonra kelimeyle bulunanlar (en uygunu önce); en çok <see cref="MaxResults"/> kayıt.</summary>
    public static string Read(JsonElement args, IReadOnlyList<KnowledgeBasePromptEntry> overflow)
    {
        var picked = ReadTopics(args, overflow.Count)
            .Concat(Search(args.TryGetProperty("query", out var query) && query.ValueKind == JsonValueKind.String ? query.GetString() : null, overflow))
            .Distinct()
            .Take(MaxResults)
            .ToList();
        if (picked.Count == 0)
            return Serialize(new
            {
                results = Array.Empty<object>(),
                note = "Bilgi Bankası'nda bu konuda bilgi bulunamadı. Bilgin olmadığını söyle, tahmin etme.",
            });

        var remaining = MaxOutputLength;
        var results = new List<object>();
        foreach (var index in picked)
        {
            if (remaining <= 0)
                break;
            var entry = overflow[index];
            var content = StorefrontAiJson.Truncate(entry.Content, remaining);
            remaining -= content.Length;
            results.Add(new { topic = index + 1, title = entry.Title, content });
        }
        return Serialize(new { results });
    }

    /// <summary>Konu numaraları (sayı ya da sayı yazan metin); listede olmayan numara atlanır.</summary>
    private static IEnumerable<int> ReadTopics(JsonElement args, int count)
    {
        if (!args.TryGetProperty("topics", out var topics) || topics.ValueKind != JsonValueKind.Array)
            yield break;
        foreach (var topic in topics.EnumerateArray())
        {
            var number = topic.ValueKind switch
            {
                JsonValueKind.Number when topic.TryGetInt32(out var n) => n,
                JsonValueKind.String when int.TryParse(topic.GetString(), out var n) => n,
                _ => 0,
            };
            if (number >= 1 && number <= count)
                yield return number - 1;
        }
    }

    /// <summary>Kelimeleri en çok geçen konular; başlıkta geçen kelime metinde geçenden ağır basar.</summary>
    private static IEnumerable<int> Search(string? query, IReadOnlyList<KnowledgeBasePromptEntry> overflow)
    {
        var stems = StorefrontSearchText.Normalize(query)
            .Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Where(w => w.Length >= MinTermLength && !StopWords.Contains(w))
            .Select(w => w.Length > StemLength ? w[..StemLength] : w)
            .Distinct()
            .Take(MaxTerms)
            .ToList();
        if (stems.Count == 0)
            return [];

        return overflow
            .Select((entry, index) => (Index: index, Score: Score(entry, stems)))
            .Where(r => r.Score > 0)
            .OrderByDescending(r => r.Score)
            .Select(r => r.Index);
    }

    private static int Score(KnowledgeBasePromptEntry entry, IReadOnlyList<string> stems)
    {
        var title = Words(entry.Title);
        var content = Words(entry.Content);
        return stems.Sum(stem => (title.Any(w => w.StartsWith(stem, StringComparison.Ordinal)) ? TitleWeight : 0)
            + (content.Any(w => w.StartsWith(stem, StringComparison.Ordinal)) ? 1 : 0));
    }

    private static string[] Words(string text) => StorefrontSearchText.Normalize(text).Split(' ', StringSplitOptions.RemoveEmptyEntries);

    private static string Serialize(object value) => JsonSerializer.Serialize(value, Json);
}
