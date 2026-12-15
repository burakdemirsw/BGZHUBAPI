using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.Marketplace;
using Extension.Application.DTOs.MarketplaceQuestions;
using Extension.Application.Services.Marketplace;
using Extension.Application.Services.MarketplaceQuestions;

namespace Extension.Persistance.Concretes.Services.MarketplaceQuestions.Adapters;

/// <summary>
/// Hepsiburada Satıcıya Sor sorularını (GET /api/v1.0/issues) ortak modele çevirir. Pencere değişiklik tarihine
/// (minModifiedAt / maxModifiedAt, UTC) uygulanır; sonradan cevaplanan veya kapanan sorular da taramaya girer.
///
/// Belgede "opsiyonel" yazsa da status verilmeyen istek boş liste döner (gerçek hesapla görüldü, 2026-12-15); bu yüzden
/// dört durum da her istekte gönderilir.
///
/// Soru bir yazışmadır (conversations): müşteri (Customer), satıcı (Merchant) ve Hepsiburada (System) mesajları. Müşterinin
/// mesajları sırayla soru metnine, satıcınınkiler cevaplara yazılır. System mesajı (süre doldu bildirimi) cevap değildir;
/// satıcı soruyu şikâyet edince Hepsiburada satıcı adına rejectReason'lı bir kapanış mesajı ekler, o da cevap sayılmaz
/// (soru zaten "Şikâyet Edildi" durumuna geçer).
/// </summary>
public sealed class HepsiburadaQuestionSourceAdapter(IHepsiburadaService hepsiburadaService) : IMarketplaceQuestionSourceAdapter
{
    // Hepsiburada sayfa başına en fazla 100 soru verir.
    private const int PageSize = 100;
    // Ürün görselinin adresinde boyut "{size}" yer tutucusuyla gelir.
    private const string ImageSizePlaceholder = "{size}";
    private const string ImageSize = "500";
    private const string CustomerSender = "Customer";
    private const string MerchantSender = "Merchant";

    private static readonly string AllStatuses = string.Join(",", Enum.GetNames<HepsiburadaQuestionStatus>());

    public string ProviderCode => "hepsiburada";

    public TimeSpan? MaxWindow => null;

    public bool IsModifiedDateWindow => true;

    public async Task<MarketplaceQuestionSourcePage> FetchAsync(Guid companyId, DateTime windowStart, DateTime windowEnd, int page, CancellationToken cancellationToken = default)
    {
        var query = new HepsiburadaQuestionQuery(
            MinModifiedAt: windowStart,
            MaxModifiedAt: windowEnd,
            Status: AllStatuses,
            SortBy: nameof(HepsiburadaQuestionSortBy.ModifiedAt),
            Desc: false,
            Page: Math.Max(1, page),
            Size: PageSize);

        var result = await hepsiburadaService.GetCustomerQuestionsAsync(companyId, query, cancellationToken);
        if (!result.Success)
            throw new InvalidOperationException(result.ErrorMessage ?? "Hepsiburada soru listesi alınamadı.");

        if (string.IsNullOrWhiteSpace(result.DataJson))
            return new MarketplaceQuestionSourcePage([], false);

        using var document = JsonDocument.Parse(result.DataJson);
        var items = Json.Items(document.RootElement, "data");

        var questions = new List<MarketplaceQuestionImport>(items.Count);
        foreach (var item in items)
        {
            if (Map(item) is { } question)
                questions.Add(question);
        }

        return new MarketplaceQuestionSourcePage(questions, ResolveHasMore(document.RootElement, page, items.Count));
    }

    private static MarketplaceQuestionImport? Map(JsonElement item)
    {
        var number = Json.String(item, "issueNumber");
        if (number is null)
            return null;

        var product = Json.Object(item, "product");
        var messages = Json.Items(item, "conversations")
            .OrderBy(message => Json.Date(message, "createdAt") ?? DateTime.MinValue)
            .ToList();

        return new MarketplaceQuestionImport(
            number,
            BuildQuestionText(messages) ?? Json.String(item, "lastContent") ?? string.Empty,
            Json.String(item, "status"),
            Json.Date(item, "createdAt") ?? DateTime.UtcNow,
            item.GetRawText())
        {
            // subject bir nesnedir ({ id, description }); Json.String nesnede description'ı okur.
            Subject = Json.String(item, "subject"),
            ExternalCustomerId = Json.String(item, "customerId"),
            ProductName = product is { } p ? Json.String(p, "name") : null,
            // Satıcının kendi stok kodu; yoksa Hepsiburada SKU'su.
            ProductCode = product is { } p2 ? Json.String(p2, "stockCode", "sku") : null,
            ImageUrl = product is { } p3 ? Json.String(p3, "imageUrl")?.Replace(ImageSizePlaceholder, ImageSize, StringComparison.Ordinal) : null,
            OrderNumber = Json.String(item, "orderNumber"),
            ExpireDate = Json.Date(item, "expireDate"),
            SourceLastModifiedDate = Json.Date(item, "lastModifiedAt"),
            Answers = MapAnswers(messages)
        };
    }

    /// <summary>Müşterinin bütün mesajları (ilk soru ve devam soruları) sırayla; mesaj yoksa null.</summary>
    private static string? BuildQuestionText(List<JsonElement> messages)
    {
        var texts = messages
            .Where(message => IsFrom(message, CustomerSender))
            .Select(MessageText)
            .Where(text => text is not null)
            .ToList();

        return texts.Count == 0 ? null : string.Join("\n\n", texts);
    }

    private static List<MarketplaceQuestionAnswerImport> MapAnswers(List<JsonElement> messages)
    {
        var answers = new List<MarketplaceQuestionAnswerImport>();
        foreach (var message in messages)
        {
            if (!IsFrom(message, MerchantSender) || Json.String(message, "rejectReason") is not null)
                continue;

            if (MessageText(message) is not { } text)
                continue;

            answers.Add(new MarketplaceQuestionAnswerImport(
                Json.String(message, "id"),
                text,
                Json.Date(message, "createdAt")));
        }

        return answers;
    }

    /// <summary>Mesaj metni; ekli dosyaların adresleri alt satırlara yazılır. İkisi de yoksa null.</summary>
    private static string? MessageText(JsonElement message)
    {
        var lines = new List<string>();
        if (Json.String(message, "content") is { } content)
            lines.Add(content);

        foreach (var file in Json.Items(message, "files"))
        {
            var url = file.ValueKind == JsonValueKind.String ? file.GetString()?.Trim() : Json.String(file, "url");
            if (!string.IsNullOrWhiteSpace(url))
                lines.Add($"Ek: {url}");
        }

        return lines.Count == 0 ? null : string.Join("\n", lines);
    }

    private static bool IsFrom(JsonElement message, string sender) =>
        string.Equals(Json.String(message, "from"), sender, StringComparison.OrdinalIgnoreCase);

    // Toplam sayfa bilgisi varsa ona, yoksa sayfanın dolu gelmesine bakılır.
    private static bool ResolveHasMore(JsonElement root, int page, int itemCount)
    {
        if (Json.String(root, "totalPageCount") is { } totalPages && int.TryParse(totalPages, out var pages))
            return page < pages;

        return itemCount >= PageSize;
    }

    /// <summary>JSON'dan büyük/küçük harf duyarsız değer okuma; boş (null) alan yok sayılır.</summary>
    private static class Json
    {
        public static string? String(JsonElement element, params string[] names)
        {
            foreach (var name in names)
            {
                if (!TryGet(element, name, out var value))
                    continue;

                var text = value.ValueKind switch
                {
                    JsonValueKind.String => value.GetString(),
                    JsonValueKind.Number => value.GetRawText(),
                    JsonValueKind.True => "true",
                    JsonValueKind.False => "false",
                    JsonValueKind.Object => String(value, "name", "description", "value"),
                    _ => null
                };
                if (!string.IsNullOrWhiteSpace(text))
                    return text.Trim();
            }

            return null;
        }

        public static DateTime? Date(JsonElement element, string name)
        {
            if (!TryGet(element, name, out var value))
                return null;

            if (value.ValueKind == JsonValueKind.Number && value.TryGetInt64(out var unixMs) && unixMs > 0)
                return DateTimeOffset.FromUnixTimeMilliseconds(unixMs).UtcDateTime;

            return value.ValueKind == JsonValueKind.String
                   && DateTimeOffset.TryParse(value.GetString(), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var parsed)
                ? parsed.UtcDateTime
                : null;
        }

        public static JsonElement? Object(JsonElement element, string name) =>
            TryGet(element, name, out var value) && value.ValueKind == JsonValueKind.Object ? value : null;

        /// <summary>Dizi alanının elemanları; alan yoksa ya da dizi değilse boş liste.</summary>
        public static List<JsonElement> Items(JsonElement element, string name) =>
            TryGet(element, name, out var value) && value.ValueKind == JsonValueKind.Array
                ? value.EnumerateArray().ToList()
                : [];

        private static bool TryGet(JsonElement element, string name, out JsonElement value)
        {
            value = default;
            if (element.ValueKind != JsonValueKind.Object)
                return false;

            foreach (var property in element.EnumerateObject())
            {
                if (string.Equals(property.Name, name, StringComparison.OrdinalIgnoreCase)
                    && property.Value.ValueKind is not (JsonValueKind.Null or JsonValueKind.Undefined))
                {
                    value = property.Value;
                    return true;
                }
            }

            return false;
        }
    }
}
