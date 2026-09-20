using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Extension.Application.DTOs.Marketplace;

/// <summary>
/// Beymen soru durumu (QnAStatus). API sayısal değer alır ve döner; sıralama Beymen dokümantasyonundaki ile aynıdır.
/// </summary>
public enum BeymenQuestionStatus
{
    /// <summary>Cevap bekliyor.</summary>
    PendingResponse = 0,

    /// <summary>Satıcı sorun bildirdi.</summary>
    IssueReported = 1,

    /// <summary>Reddedildi.</summary>
    Rejected = 2,

    /// <summary>Beymen kontrolü bekleniyor.</summary>
    PendingPlatformReview = 3,

    /// <summary>Satıcı tarafından cevaplandı.</summary>
    MerchantResponded = 4,

    /// <summary>Beymen tarafından cevaplandı.</summary>
    PlatformResponded = 5
}

/// <summary>
/// Beymen müşteri soruları listesi response modeli (GET /questions/filter).
/// </summary>
public sealed class BeymenQuestionResponse
{
    [JsonPropertyName("items")]
    public List<BeymenQuestion> Items { get; set; } = [];

    [JsonPropertyName("page")]
    [JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)]
    public int? Page { get; set; }

    [JsonPropertyName("itemsPerPage")]
    [JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)]
    public int? ItemsPerPage { get; set; }

    [JsonPropertyName("pageCount")]
    [JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)]
    public int? PageCount { get; set; }

    [JsonPropertyName("total")]
    [JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)]
    public int? Total { get; set; }
}

public sealed class BeymenQuestion
{
    /// <summary>Yanıtlama ve sorun bildirme isteklerinde yol parametresi olarak kullanılan değer.</summary>
    [JsonPropertyName("id")]
    [JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)]
    public long? Id { get; set; }

    [JsonPropertyName("productName")]
    public string? ProductName { get; set; }

    [JsonPropertyName("modelCode")]
    public string? ModelCode { get; set; }

    [JsonPropertyName("color")]
    public string? Color { get; set; }

    [JsonPropertyName("size")]
    public string? Size { get; set; }

    [JsonPropertyName("brandName")]
    public string? BrandName { get; set; }

    [JsonPropertyName("question")]
    public string? Question { get; set; }

    [JsonPropertyName("answer")]
    public string? Answer { get; set; }

    [JsonPropertyName("imageUrl")]
    public string? ImageUrl { get; set; }

    /// <summary>Sayısal durum; anlamı için <see cref="BeymenQuestionStatus"/>.</summary>
    [JsonPropertyName("status")]
    [JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)]
    public int? Status { get; set; }

    /// <summary>Sorunun cevaplanması gereken son tarih.</summary>
    [JsonPropertyName("maxPermittedResponseTime")]
    public DateTime? MaxPermittedResponseTime { get; set; }

    /// <summary>Son aksiyon (yanıt/sorun bildirme) tarihi.</summary>
    [JsonPropertyName("actionDate")]
    public DateTime? ActionDate { get; set; }

    [JsonPropertyName("createdDate")]
    public DateTime? CreatedDate { get; set; }
}
