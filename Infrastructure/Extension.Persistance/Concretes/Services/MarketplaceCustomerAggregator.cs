using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.Marketplace;
using Domain.Exceptions;

namespace Extension.Persistance.Concretes.Services;
/// <summary>
/// Tek bir sipariş (Hepsiburada'da sipariş satırı) üzerinden okunan müşteri izi.
/// Pazaryerlerinde müşteri listeleme API'si olmadığı için profiller bu izlerin gruplanmasıyla üretilir.
/// </summary>
internal sealed record MarketplaceCustomerOrderFact(
    string? CustomerId,
    string? FullName,
    string? Email,
    string? Phone,
    string? OrderNumber,
    DateTime? OrderDate,
    decimal? Amount,
    string? CurrencyCode,
    MarketplaceCustomerAddress? Address);

/// <summary>
/// Tek bir sipariş sayfasının müşteri izleri ve devam sayfası olup olmadığı.
/// </summary>
internal sealed record MarketplaceCustomerPageResult(
    IReadOnlyList<MarketplaceCustomerOrderFact> Facts,
    bool HasNextPage);

/// <summary>
/// Sipariş sayfası getirici: verilen tarih penceresi ve 0 tabanlı sayfa için izleri döner.
/// </summary>
internal delegate Task<MarketplaceCustomerPageResult> FetchCustomerOrderPage(
    DateTime windowStart,
    DateTime windowEnd,
    int pageIndex,
    CancellationToken cancellationToken);

/// <summary>
/// Trendyol, Boyner, Hepsiburada ve Beymen sipariş kayıtlarından müşteri profili türetir.
/// Eşleştirme aksan ve büyük/küçük harf duyarsızdır; telefon karşılaştırması son 10 hane üzerinden yapılır.
/// </summary>
internal static class MarketplaceCustomerAggregator
{
    private const int PhoneSignificantDigits = 10;
    private const int DefaultMaxRequests = 10;

    public static bool HasAnyFilter(string? customerId, string? email, string? name, string? phone) =>
        !string.IsNullOrWhiteSpace(customerId) ||
        !string.IsNullOrWhiteSpace(email) ||
        !string.IsNullOrWhiteSpace(name) ||
        !string.IsNullOrWhiteSpace(phone);

    /// <summary>
    /// Boş tarihleri varsayılan aralıkla doldurur; başlangıç bitişten büyükse hata fırlatır.
    /// </summary>
    public static (DateTime StartDate, DateTime EndDate) ResolveDateRange(DateTime? startDate, DateTime? endDate, TimeSpan defaultRange)
    {
        var resolvedEnd = endDate ?? DateTime.Now;
        var resolvedStart = startDate ?? resolvedEnd.Subtract(defaultRange);

        if (resolvedStart > resolvedEnd)
            throw AppErrors.MarketplaceCustomerInvalidDateRange;

        return (resolvedStart, resolvedEnd);
    }

    public static int ClampMaxRequests(int requested, int upperBound) =>
        Math.Clamp(requested <= 0 ? DefaultMaxRequests : requested, 1, upperBound);

    /// <summary>
    /// Tarih aralığını en yeniden eskiye doğru pencerelere böler, her pencereyi sayfa sayfa okur ve
    /// filtrelere uyan izleri profillere dönüştürür. maxRequests aşılırsa tarama kesilir (IsTruncated).
    /// </summary>
    public static async Task<MarketplaceCustomerResponse> ScanAsync(
        string provider,
        DateTime startDate,
        DateTime endDate,
        TimeSpan maxWindow,
        int maxRequests,
        string? customerId,
        string? email,
        string? name,
        string? phone,
        FetchCustomerOrderPage fetchPage,
        CancellationToken cancellationToken)
    {
        var facts = new List<MarketplaceCustomerOrderFact>();
        var requestCount = 0;
        var scannedOrderCount = 0;
        var isTruncated = false;
        var windowEnd = endDate;

        while (true)
        {
            var remaining = windowEnd - startDate;
            var windowStart = remaining <= maxWindow ? startDate : windowEnd - maxWindow;

            for (var page = 0; ; page++)
            {
                if (requestCount >= maxRequests)
                {
                    isTruncated = true;
                    break;
                }

                cancellationToken.ThrowIfCancellationRequested();

                var pageResult = await fetchPage(windowStart, windowEnd, page, cancellationToken);
                requestCount++;
                scannedOrderCount += pageResult.Facts.Count;
                facts.AddRange(pageResult.Facts.Where(fact => Matches(fact, customerId, email, name, phone)));

                if (!pageResult.HasNextPage)
                    break;
            }

            if (isTruncated || windowStart <= startDate)
                break;

            windowEnd = windowStart;
        }

        return new MarketplaceCustomerResponse(
            provider,
            Aggregate(facts),
            startDate,
            endDate,
            scannedOrderCount,
            requestCount,
            isTruncated);
    }

    /// <summary>
    /// Verilen filtrelerin tamamı (AND) eşleşiyorsa true döner; boş filtreler atlanır.
    /// </summary>
    public static bool Matches(MarketplaceCustomerOrderFact fact, string? customerId, string? email, string? name, string? phone)
    {
        if (!string.IsNullOrWhiteSpace(customerId) &&
            !string.Equals(fact.CustomerId?.Trim(), customerId.Trim(), StringComparison.OrdinalIgnoreCase))
            return false;

        if (!string.IsNullOrWhiteSpace(email) &&
            !string.Equals(NormalizeText(fact.Email), NormalizeText(email), StringComparison.Ordinal))
            return false;

        if (!string.IsNullOrWhiteSpace(phone) && !PhonesMatch(fact.Phone, phone))
            return false;

        if (!string.IsNullOrWhiteSpace(name) && !NameMatches(fact.FullName, name))
            return false;

        return true;
    }

    /// <summary>
    /// İzleri müşteri kimliği, yoksa e-posta, telefon veya ad üzerinden gruplar; en son sipariş veren önce gelir.
    /// </summary>
    public static List<MarketplaceCustomerProfile> Aggregate(IEnumerable<MarketplaceCustomerOrderFact> facts)
    {
        return facts
            .GroupBy(ResolveGroupKey)
            .Where(group => group.Key.Length > 0)
            .Select(BuildProfile)
            .OrderByDescending(profile => profile.LastOrderDate ?? DateTime.MinValue)
            .ToList();
    }

    public static DateTime? FromUnixMilliseconds(long? value) =>
        value.HasValue ? DateTimeOffset.FromUnixTimeMilliseconds(value.Value).LocalDateTime : null;

    /// <summary>
    /// Boş olmayan parçaları tek boşlukla birleştirir; hepsi boşsa null döner.
    /// </summary>
    public static string? JoinName(params string?[] parts)
    {
        var joined = string.Join(' ', parts.Where(part => !string.IsNullOrWhiteSpace(part)).Select(part => part!.Trim()));
        return joined.Length == 0 ? null : joined;
    }

    /// <summary>
    /// Aksanları kaldırır, küçük harfe çevirir ve fazla boşlukları teke indirir. Türkçe "ı" karşılaştırma için "i" sayılır.
    /// </summary>
    public static string NormalizeText(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return string.Empty;

        var decomposed = value.Trim().ToLowerInvariant().Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(decomposed.Length);
        var previousWasSpace = false;

        foreach (var character in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(character) == UnicodeCategory.NonSpacingMark)
                continue;

            if (char.IsWhiteSpace(character))
            {
                if (!previousWasSpace)
                    builder.Append(' ');
                previousWasSpace = true;
                continue;
            }

            builder.Append(character == 'ı' ? 'i' : character);
            previousWasSpace = false;
        }

        return builder.ToString().Trim();
    }

    public static string NormalizePhone(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return string.Empty;

        var digits = new string(value.Where(char.IsDigit).ToArray());
        return digits.Length > PhoneSignificantDigits
            ? digits[^PhoneSignificantDigits..]
            : digits;
    }

    private static bool PhonesMatch(string? factPhone, string queryPhone)
    {
        var left = NormalizePhone(factPhone);
        var right = NormalizePhone(queryPhone);
        return left.Length > 0 && right.Length > 0 && string.Equals(left, right, StringComparison.Ordinal);
    }

    // Sorgudaki her kelime tam adın içinde geçiyorsa eşleşir; kelime sırası önemsizdir.
    private static bool NameMatches(string? factName, string queryName)
    {
        var normalizedFactName = NormalizeText(factName);
        if (normalizedFactName.Length == 0)
            return false;

        var tokens = NormalizeText(queryName).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return tokens.Length > 0 && tokens.All(token => normalizedFactName.Contains(token, StringComparison.Ordinal));
    }

    private static string ResolveGroupKey(MarketplaceCustomerOrderFact fact)
    {
        if (!string.IsNullOrWhiteSpace(fact.CustomerId))
            return $"id:{fact.CustomerId.Trim()}";

        var email = NormalizeText(fact.Email);
        if (email.Length > 0)
            return $"email:{email}";

        var phone = NormalizePhone(fact.Phone);
        if (phone.Length > 0)
            return $"phone:{phone}";

        var name = NormalizeText(fact.FullName);
        return name.Length > 0 ? $"name:{name}" : string.Empty;
    }

    private static MarketplaceCustomerProfile BuildProfile(IGrouping<string, MarketplaceCustomerOrderFact> group)
    {
        var ordered = group
            .OrderByDescending(fact => fact.OrderDate ?? DateTime.MinValue)
            .ToList();

        var orderNumbers = ordered
            .Select(fact => fact.OrderNumber?.Trim())
            .Where(orderNumber => !string.IsNullOrEmpty(orderNumber))
            .Select(orderNumber => orderNumber!)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        return new MarketplaceCustomerProfile(
            FirstNonEmpty(ordered.Select(fact => fact.CustomerId)),
            FirstNonEmpty(ordered.Select(fact => fact.FullName)),
            FirstNonEmpty(ordered.Select(fact => fact.Email)),
            FirstNonEmpty(ordered.Select(fact => fact.Phone)),
            orderNumbers.Count,
            ordered.Sum(fact => fact.Amount ?? 0m),
            FirstNonEmpty(ordered.Select(fact => fact.CurrencyCode)),
            ordered.Min(fact => fact.OrderDate),
            ordered.Max(fact => fact.OrderDate),
            orderNumbers,
            ordered.Select(fact => fact.Address).FirstOrDefault(address => address is not null));
    }

    private static string? FirstNonEmpty(IEnumerable<string?> values) =>
        values.FirstOrDefault(value => !string.IsNullOrWhiteSpace(value))?.Trim();
}
