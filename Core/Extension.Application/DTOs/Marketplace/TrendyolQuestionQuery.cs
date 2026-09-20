using System;

namespace Extension.Application.DTOs.Marketplace;

/// <summary>
/// Trendyol müşteri sorularını filtreleme parametreleri (getQuestionFilter).
/// Tarih verilmezse Trendyol son 1 haftayı döner; StartDate-EndDate aralığı en fazla 14 gün olabilir.
/// </summary>
/// <param name="Status">WAITING_FOR_ANSWER, ANSWERED, REPORTED, REJECTED veya UNANSWERED.</param>
/// <param name="Barcode">Yalnızca bu barkoda ait ürünün soruları.</param>
/// <param name="StartDate">Bu tarihten sonra oluşturulan sorular.</param>
/// <param name="EndDate">Bu tarihe kadar oluşturulan sorular.</param>
/// <param name="OrderByField">CreatedDate (varsayılan) veya LastModifiedDate.</param>
/// <param name="OrderByDirection">DESC (varsayılan, yeniden eskiye) veya ASC.</param>
/// <param name="Page">0 tabanlı sayfa numarası.</param>
/// <param name="Size">Sayfa boyutu, en fazla 50.</param>
public sealed record TrendyolQuestionQuery(
    string? Status = null,
    string? Barcode = null,
    DateTime? StartDate = null,
    DateTime? EndDate = null,
    string? OrderByField = null,
    string? OrderByDirection = null,
    int Page = 0,
    int Size = 20);

/// <summary>
/// Trendyol müşteri sorusuna cevap isteği (createAnswer).
/// Yalnızca WAITING_FOR_ANSWER durumundaki sorular cevaplanabilir; metin 10-2000 karakter olmalıdır.
/// </summary>
/// <param name="QuestionId">Cevaplanacak sorunun Trendyol id değeri.</param>
/// <param name="Text">Müşteriye yayınlanacak cevap metni.</param>
public sealed record TrendyolAnswerQuestionRequest(
    long? QuestionId = null,
    string? Text = null);
