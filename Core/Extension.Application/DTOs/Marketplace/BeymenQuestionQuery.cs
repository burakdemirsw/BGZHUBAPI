using System;

namespace Extension.Application.DTOs.Marketplace;

/// <summary>
/// Beymen müşteri sorularını filtreleme parametreleri (GET /questions/filter).
/// </summary>
/// <param name="ProductName">Aranan ürün adı.</param>
/// <param name="ModelCode">Aranan ürünün model kodu.</param>
/// <param name="Color">Aranan renk.</param>
/// <param name="BrandName">Aranan marka adı.</param>
/// <param name="Status">
/// Soru durumu; <see cref="BeymenQuestionStatus"/> adı (örn. PendingResponse) veya sayısal karşılığı (0-5) verilebilir.
/// </param>
/// <param name="StartDate">Bu tarihten sonra oluşturulan sorular.</param>
/// <param name="EndDate">Bu tarihe kadar oluşturulan sorular.</param>
/// <param name="Page">0 tabanlı sayfa numarası.</param>
/// <param name="Size">Sayfa boyutu; Beymen varsayılanı 10.</param>
public sealed record BeymenQuestionQuery(
    string? ProductName = null,
    string? ModelCode = null,
    string? Color = null,
    string? BrandName = null,
    string? Status = null,
    DateTime? StartDate = null,
    DateTime? EndDate = null,
    int Page = 0,
    int Size = 10);

/// <summary>
/// Beymen müşteri sorusuna yanıt isteği (POST /questions/{id}/answer).
/// Yanıt müşteriye yayınlanır; yalnızca cevap bekleyen (PendingResponse) sorular için anlamlıdır.
/// </summary>
/// <param name="QuestionId">Yanıtlanacak sorunun Beymen id değeri.</param>
/// <param name="Answer">Müşteriye gösterilecek yanıt metni.</param>
public sealed record BeymenAnswerQuestionRequest(
    long? QuestionId = null,
    string? Answer = null);

/// <summary>
/// Beymen müşteri sorusu için sorun bildirme isteği (POST /questions/{id}/report-issue).
/// Uygunsuz içerik gibi durumlarda soru Beymen incelemesine gönderilir.
/// </summary>
/// <param name="QuestionId">Sorun bildirilecek sorunun Beymen id değeri.</param>
/// <param name="ReportReason">Sorun bildirme nedeni.</param>
public sealed record BeymenReportQuestionIssueRequest(
    long? QuestionId = null,
    string? ReportReason = null);
