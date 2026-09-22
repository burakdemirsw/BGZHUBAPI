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
/// (minModifiedAt / maxModifiedAt) uygulanır; sonradan cevaplanan veya kapanan sorular da taramaya girer.
///
/// Yanıt şeması Hepsiburada tarafından belgelenmediği için alanlar birden fazla olası adla okunur
/// (ör. soru numarası "number" / "issueNumber" / "id"). Gerçek yanıtla doğrulandıkça aday listeleri daraltılmalıdır.
/// </summary>
public sealed class HepsiburadaQuestionSourceAdapter(IHepsiburadaService hepsiburadaService) : IMarketplaceQuestionSourceAdapter
{
    private const int PageSize = 25;

    public string ProviderCode => "hepsiburada";

    public TimeSpan? MaxWindow => null;

    public bool IsModifiedDateWindow => true;

    public async Task<MarketplaceQuestionSourcePage> FetchAsync(Guid companyId, DateTime windowStart, DateTime windowEnd, int page, CancellationToken cancellationToken = default)
    {
        var query = new HepsiburadaQuestionQuery(
            MinModifiedAt: windowStart,
            MaxModifiedAt: windowEnd,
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
        var items = FindItems(document.RootElement);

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
        var number = Json.String(item, "number", "issueNumber", "id");
        if (number is null)
            return null;

        var product = Json.Object(item, "product");
        var customer = Json.Object(item, "customer");

        return new MarketplaceQuestionImport(
            number,
            Json.String(item, "question", "questionText", "text", "content", "message", "description") ?? string.Empty,
            Json.String(item, "status", "statusCode"),
            Json.Date(item, "createdAt", "createDate", "createdDate", "creationDate") ?? DateTime.UtcNow,
            item.GetRawText())
        {
            Subject = Json.String(item, "subject", "subjectName", "topic"),
            CustomerName = Json.String(item, "customerName", "userName") ?? (customer is { } c ? Json.String(c, "name", "fullName") : null),
            ExternalCustomerId = Json.String(item, "customerId") ?? (customer is { } c2 ? Json.String(c2, "id") : null),
            ProductName = Json.String(item, "productName") ?? (product is { } p ? Json.String(p, "name", "productName") : null),
            ProductCode = Json.String(item, "merchantSku", "sku", "hbSku", "productSku") ?? (product is { } p2 ? Json.String(p2, "merchantSku", "sku", "hbSku") : null),
            Barcode = Json.String(item, "barcode") ?? (product is { } p3 ? Json.String(p3, "barcode") : null),
            ProductUrl = Json.String(item, "productUrl", "url") ?? (product is { } p4 ? Json.String(p4, "url", "productUrl") : null),
            ImageUrl = Json.String(item, "imageUrl", "productImageUrl") ?? (product is { } p5 ? Json.String(p5, "imageUrl", "image") : null),
            OrderNumber = Json.String(item, "orderNumber"),
            ExpireDate = Json.Date(item, "expireDate", "expiredAt", "expireAt"),
            SourceLastModifiedDate = Json.Date(item, "modifiedAt", "lastModifiedAt", "updatedAt", "modifiedDate"),
            Answers = MapAnswers(item)
        };
    }

    private static List<MarketplaceQuestionAnswerImport> MapAnswers(JsonElement item)
    {
        var answers = new List<MarketplaceQuestionAnswerImport>();

        if (Json.Array(item, "answers") is { } array)
        {
            foreach (var answer in array.EnumerateArray())
            {
                var text = answer.ValueKind == JsonValueKind.String
                    ? answer.GetString()
                    : Json.String(answer, "answer", "text", "content", "message");
                if (string.IsNullOrWhiteSpace(text))
                    continue;

                answers.Add(new MarketplaceQuestionAnswerImport(
                    answer.ValueKind == JsonValueKind.Object ? Json.String(answer, "id", "answerId") : null,
                    text.Trim(),
                    answer.ValueKind == JsonValueKind.Object ? Json.Date(answer, "createdAt", "createDate", "answeredAt") : null));
            }
        }
        else if (Json.String(item, "answer", "answerText") is { } singleAnswer)
        {
            answers.Add(new MarketplaceQuestionAnswerImport(null, singleAnswer.Trim(), Json.Date(item, "answeredAt", "answerDate")));
        }

        return answers;
    }

    private static List<JsonElement> FindItems(JsonElement root)
    {
        if (root.ValueKind == JsonValueKind.Array)
            return root.EnumerateArray().ToList();

        return Json.Array(root, "data", "items", "issues", "content") is { } array
            ? array.EnumerateArray().ToList()
            : [];
    }

    // Toplam sayfa bilgisi varsa ona, yoksa sayfanın dolu gelmesine bakılır.
    private static bool ResolveHasMore(JsonElement root, int page, int itemCount)
    {
        if (root.ValueKind == JsonValueKind.Object)
        {
            if (Json.String(root, "totalPages", "pageCount") is { } totalPages && int.TryParse(totalPages, out var pages))
                return page < pages;

            if (Json.String(root, "totalCount", "totalElements", "total") is { } total && int.TryParse(total, out var count))
                return page * PageSize < count;
        }

        return itemCount >= PageSize;
    }

    /// <summary>Şeması belirsiz JSON'dan aday adlarla (büyük/küçük harf duyarsız) değer okuma.</summary>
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

        public static DateTime? Date(JsonElement element, params string[] names)
        {
            foreach (var name in names)
            {
                if (!TryGet(element, name, out var value))
                    continue;

                if (value.ValueKind == JsonValueKind.Number && value.TryGetInt64(out var unixMs) && unixMs > 0)
                    return DateTimeOffset.FromUnixTimeMilliseconds(unixMs).UtcDateTime;

                if (value.ValueKind == JsonValueKind.String
                    && DateTimeOffset.TryParse(value.GetString(), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var parsed))
                    return parsed.UtcDateTime;
            }

            return null;
        }

        public static JsonElement? Object(JsonElement element, string name) =>
            TryGet(element, name, out var value) && value.ValueKind == JsonValueKind.Object ? value : null;

        public static JsonElement? Array(JsonElement element, params string[] names)
        {
            foreach (var name in names)
            {
                if (TryGet(element, name, out var value) && value.ValueKind == JsonValueKind.Array)
                    return value;
            }

            return null;
        }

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
