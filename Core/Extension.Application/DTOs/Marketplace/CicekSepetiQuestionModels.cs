using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Extension.Application.DTOs.Marketplace;

/// <summary>
/// Çiçeksepeti ürün soruları response modeli (GET /sellerquestions).
/// </summary>
public sealed class CicekSepetiQuestionResponse
{
    [JsonPropertyName("items")]
    public List<CicekSepetiQuestion> Items { get; set; } = [];

    [JsonPropertyName("hasNextPage")]
    [JsonConverter(typeof(FlexibleBooleanJsonConverter))]
    public bool? HasNextPage { get; set; }
}

[JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)]
public sealed class CicekSepetiQuestion
{
    /// <summary>Soru (chat) id'si; cevaplama isteğinde yol parametresidir.</summary>
    [JsonPropertyName("id")]
    [JsonConverter(typeof(NumberOrStringJsonConverter))]
    public string? Id { get; set; }

    [JsonPropertyName("product")]
    public CicekSepetiQuestionProduct? Product { get; set; }

    [JsonPropertyName("question")]
    public string? Question { get; set; }

    [JsonPropertyName("answer")]
    public string? Answer { get; set; }

    [JsonPropertyName("questionDate")]
    public string? QuestionDate { get; set; }

    [JsonPropertyName("answered")]
    [JsonConverter(typeof(FlexibleBooleanJsonConverter))]
    public bool? Answered { get; set; }

    [JsonPropertyName("agentActionId")]
    public int? AgentActionId { get; set; }

    [JsonPropertyName("agentActionText")]
    public string? AgentActionText { get; set; }

    [JsonPropertyName("branchActionId")]
    public int? BranchActionId { get; set; }

    [JsonPropertyName("branchActionDetailId")]
    public int? BranchActionDetailId { get; set; }

    [JsonPropertyName("branchDescription")]
    public string? BranchDescription { get; set; }

    [JsonPropertyName("agentDescription")]
    public string? AgentDescription { get; set; }

    [JsonPropertyName("answerDate")]
    public string? AnswerDate { get; set; }

    /// <summary>"Soru ve cevabı yayınla" seçildiyse sitede gösterim durumu.</summary>
    [JsonPropertyName("approve")]
    [JsonConverter(typeof(FlexibleBooleanJsonConverter))]
    public bool? Approve { get; set; }
}

public sealed class CicekSepetiQuestionProduct
{
    [JsonPropertyName("code")]
    public string? Code { get; set; }

    [JsonPropertyName("name")]
    public string? Name { get; set; }

    [JsonPropertyName("url")]
    public string? Url { get; set; }

    [JsonPropertyName("imageUrl")]
    public string? ImageUrl { get; set; }
}
