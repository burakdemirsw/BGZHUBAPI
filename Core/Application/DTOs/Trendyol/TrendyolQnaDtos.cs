using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Application.DTOs.Trendyol;

// ══════════════════════════════════════
//  TRENDYOL Q&A DTOs
// ══════════════════════════════════════

/// <summary>
/// Trendyol bağlantı testi isteği.
/// </summary>
public record TrendyolTestConnectionRequest(
    Guid IntegrationUserId,
    Guid CompanyId);

/// <summary>
/// Trendyol müşteri soruları filtreleme isteği.
/// </summary>
public record TrendyolQuestionsFilterRequest(
    Guid IntegrationUserId,
    Guid CompanyId,
    string? Barcode = null,
    int Page = 0,
    int Size = 20,
    DateTime? StartDate = null,
    DateTime? EndDate = null,
    TrendyolQuestionStatus? Status = null,
    TrendyolOrderByField? OrderByField = null,
    TrendyolOrderByDirection? OrderByDirection = null);

/// <summary>
/// Trendyol soru statüleri.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum TrendyolQuestionStatus
{
    WAITING_FOR_ANSWER,
    ANSWERED,
    REPORTED,
    REJECTED,
    UNANSWERED
}

/// <summary>
/// Trendyol sıralama alanları.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum TrendyolOrderByField
{
    LastModifiedDate,
    CreatedDate
}

/// <summary>
/// Trendyol sıralama yönü.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum TrendyolOrderByDirection
{
    ASC,
    DESC
}

/// <summary>
/// Trendyol sorular sayfalı API yanıtı.
/// </summary>
public record TrendyolQuestionsPagedResponse(
    List<TrendyolQuestionDto> Content,
    int Page,
    int Size,
    long TotalElements,
    int TotalPages);

/// <summary>
/// Trendyol müşteri sorusu.
/// </summary>
public record TrendyolQuestionDto(
    long Id,
    string? Text,
    long CustomerId,
    string? UserName,
    bool ShowUserName,
    string? Status,
    long CreationDate,
    bool Public,
    string? Reason,
    string? ReportReason,
    long? ReportedDate,
    long? RejectedDate,
    string? AnsweredDateMessage,
    string? ImageUrl,
    string? ProductName,
    string? ProductMainId,
    string? WebUrl,
    TrendyolAnswerDto? Answer,
    TrendyolAnswerDto? RejectedAnswer);

/// <summary>
/// Trendyol soru cevabı.
/// HasPrivateInfo ve Reason alanları her yanıtta dönmeyebilir (ANSWERED statüsünde gelmez).
/// </summary>
public record TrendyolAnswerDto(
    long Id,
    string? Text,
    long CreationDate,
    bool? HasPrivateInfo = null,
    string? Reason = null);

/// <summary>
/// Trendyol soruya cevap verme isteği.
/// </summary>
public record TrendyolAnswerQuestionRequest(
    Guid IntegrationUserId,
    Guid CompanyId,
    long QuestionId,
    string Text);

/// <summary>
/// Trendyol soruya cevap verme yanıtı.
/// </summary>
public record TrendyolAnswerQuestionResponse(
    long AnswerId);

/// <summary>
/// Trendyol tek soru çekme isteği.
/// </summary>
public record TrendyolGetQuestionByIdRequest(
    Guid IntegrationUserId,
    Guid CompanyId,
    long QuestionId);

// ══════════════════════════════════════
//  TRENDYOL SORU SENKRONİZASYON
// ══════════════════════════════════════

/// <summary>
/// Trendyol sorularını çekip müşteri ve conversation oluşturma isteği.
/// CompanyId bazında çalışır; IntegrationUserId üzerinden Trendyol API'sine bağlanır.
/// StartDate/EndDate UTC DateTime olarak alınır, servis katmanında epoch ms'ye dönüştürülür.
/// </summary>
public record TrendyolSyncQuestionsRequest(
    Guid IntegrationUserId,
    Guid CompanyId,
    Guid UserId,
    DateTime? StartDate = null,
    DateTime? EndDate = null,
    TrendyolQuestionStatus? Status = null,
    int Page = 0,
    int Size = 50);

/// <summary>
/// Trendyol soru senkronizasyon sonucu.
/// </summary>
public record TrendyolSyncQuestionsResponse(
    int TotalQuestionsFetched,
    int NewCustomersCreated,
    int NewConversationsCreated,
    int NewMessagesCreated,
    int SkippedAlreadyExists,
    List<TrendyolSyncedQuestionDetail> Details);

/// <summary>
/// Senkronize edilen her bir soru için detay bilgisi.
/// </summary>
public record TrendyolSyncedQuestionDetail(
    long TrendyolQuestionId,
    Guid CustomerId,
    Guid ConversationId,
    Guid? MessageId,
    bool IsNewCustomer,
    bool IsNewConversation);


/// <summary>
/// Trendyol marka listesi çekme isteği.
/// </summary>
public record TrendyolGetBrandsRequest(
    Guid IntegrationUserId,
    Guid CompanyId,
    int Page = 1,
    int Size = 1000);

public class TrendyolBrand
{
    public int Id { get; set; }
    public string Name { get; set; }
}