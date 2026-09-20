using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Extension.Application.DTOs.Marketplace;

/// <summary>
/// Trendyol müşteri soruları listesi response modeli (getQuestionFilter).
/// </summary>
public sealed class TrendyolQuestionResponse
{
    [JsonPropertyName("page")]
    public int? Page { get; set; }

    [JsonPropertyName("size")]
    public int? Size { get; set; }

    [JsonPropertyName("totalPages")]
    public int? TotalPages { get; set; }

    [JsonPropertyName("totalElements")]
    public int? TotalElements { get; set; }

    [JsonPropertyName("content")]
    public List<TrendyolQuestion> Content { get; set; } = [];
}

public sealed class TrendyolQuestion
{
    [JsonPropertyName("id")]
    public long? Id { get; set; }

    [JsonPropertyName("text")]
    public string? Text { get; set; }

    [JsonPropertyName("customerId")]
    public long? CustomerId { get; set; }

    [JsonPropertyName("userName")]
    public string? UserName { get; set; }

    [JsonPropertyName("showUserName")]
    public bool? IsUserNameShown { get; set; }

    [JsonPropertyName("status")]
    public string? Status { get; set; }

    [JsonPropertyName("creationDate")]
    public long? CreationDate { get; set; }

    [JsonPropertyName("public")]
    public bool? IsPublic { get; set; }

    [JsonPropertyName("reason")]
    public string? Reason { get; set; }

    [JsonPropertyName("reportReason")]
    public string? ReportReason { get; set; }

    [JsonPropertyName("reportedDate")]
    public long? ReportedDate { get; set; }

    [JsonPropertyName("rejectedDate")]
    public long? RejectedDate { get; set; }

    [JsonPropertyName("answeredDateMessage")]
    public string? AnsweredDateMessage { get; set; }

    [JsonPropertyName("imageUrl")]
    public string? ImageUrl { get; set; }

    [JsonPropertyName("productName")]
    public string? ProductName { get; set; }

    [JsonPropertyName("productMainId")]
    public string? ProductMainId { get; set; }

    [JsonPropertyName("webUrl")]
    public string? WebUrl { get; set; }

    [JsonPropertyName("answer")]
    public TrendyolQuestionAnswer? Answer { get; set; }

    [JsonPropertyName("rejectedAnswer")]
    public TrendyolQuestionAnswer? RejectedAnswer { get; set; }
}

public sealed class TrendyolQuestionAnswer
{
    [JsonPropertyName("id")]
    public long? Id { get; set; }

    [JsonPropertyName("text")]
    public string? Text { get; set; }

    [JsonPropertyName("creationDate")]
    public long? CreationDate { get; set; }

    [JsonPropertyName("hasPrivateInfo")]
    public bool? HasPrivateInfo { get; set; }

    [JsonPropertyName("reason")]
    public string? Reason { get; set; }
}

/// <summary>
/// Trendyol soru cevaplama response modeli (createAnswer).
/// </summary>
public sealed class TrendyolAnswerQuestionResponse
{
    [JsonPropertyName("answerId")]
    public long? AnswerId { get; set; }
}
