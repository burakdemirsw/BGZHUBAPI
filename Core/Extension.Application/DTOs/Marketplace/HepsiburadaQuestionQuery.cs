using System;
using System.Collections.Generic;

namespace Extension.Application.DTOs.Marketplace;

/// <summary>
/// Hepsiburada Satıcıya Sor soru durumu. API sayısal değer alır ve döner.
/// </summary>
public enum HepsiburadaQuestionStatus
{
    /// <summary>Soru yanıt bekliyor.</summary>
    WaitingForAnswer = 1,

    /// <summary>Soru yanıtlandı.</summary>
    Answered = 2,

    /// <summary>Soru satıcı tarafından şikayet edildi.</summary>
    Rejected = 3,

    /// <summary>Süresi içinde yanıtlanmadığı için otomatik kapatıldı.</summary>
    AutoClosed = 4
}

/// <summary>
/// Hepsiburada Satıcıya Sor sıralama alanı. API sayısal değer bekler.
/// </summary>
public enum HepsiburadaQuestionSortBy
{
    /// <summary>Soru oluşturulma tarihi (varsayılan).</summary>
    CreatedAt = 0,

    /// <summary>Son değiştirilme tarihi.</summary>
    ModifiedAt = 1
}

/// <summary>
/// Hepsiburada Satıcıya Sor soru listesi parametreleri (GET /api/v1.0/issues).
/// Satıcının soruyu cevaplamak için 1 iş günü vardır; kalan süre yanıttaki "expireDate" alanında gelir.
/// </summary>
/// <param name="Source">Soru kaynağı: 1 siparişle ilgili değil, 2 siparişle ilgili. Boş ise hepsi.</param>
/// <param name="Subject">Sorunun konusu.</param>
/// <param name="MinCreatedAt">Bu tarihten sonra oluşturulan sorular.</param>
/// <param name="MaxCreatedAt">Bu tarihe kadar oluşturulan sorular.</param>
/// <param name="MinModifiedAt">Bu tarihten sonra değiştirilen sorular.</param>
/// <param name="MaxModifiedAt">Bu tarihe kadar değiştirilen sorular.</param>
/// <param name="IssueNumber">Tek bir sorunun numarası.</param>
/// <param name="Status">
/// Soru durumları; <see cref="HepsiburadaQuestionStatus"/> adı (örn. WaitingForAnswer) veya 1-4 arası sayısal karşılığı.
/// Birden fazla durum virgülle ayrılarak verilir (örn. "WaitingForAnswer,Answered"); her biri ayrı status parametresi olarak gönderilir.
/// </param>
/// <param name="Search">Arama metni.</param>
/// <param name="SortBy"><see cref="HepsiburadaQuestionSortBy"/> adı veya sayısal karşılığı; varsayılan CreatedAt.</param>
/// <param name="Desc">Azalan sıralama; varsayılan true.</param>
/// <param name="Page">1 tabanlı sayfa numarası; varsayılan 1.</param>
/// <param name="Size">Sayfa başına eleman sayısı; varsayılan 25.</param>
public sealed record HepsiburadaQuestionQuery(
    int? Source = null,
    string? Subject = null,
    DateTime? MinCreatedAt = null,
    DateTime? MaxCreatedAt = null,
    DateTime? MinModifiedAt = null,
    DateTime? MaxModifiedAt = null,
    long? IssueNumber = null,
    string? Status = null,
    string? Search = null,
    string? SortBy = null,
    bool Desc = true,
    int Page = 1,
    int Size = 25);

/// <summary>
/// Hepsiburada Satıcıya Sor cevap isteği (POST /api/v1.0/issues/{number}/answer).
/// Yalnızca WaitingForAnswer durumundaki ve süresi (expireDate) dolmamış sorular cevaplanabilir; cevap müşteriye yayınlanır.
/// </summary>
/// <param name="IssueNumber">Cevaplanacak sorunun numarası.</param>
/// <param name="Answer">Yanıt içeriği, en fazla 2000 karakter.</param>
/// <param name="Files">Yanıtla birlikte gönderilecek opsiyonel dosya ekleri.</param>
public sealed record HepsiburadaAnswerQuestionRequest(
    long? IssueNumber = null,
    string? Answer = null,
    IReadOnlyList<HepsiburadaAnswerAttachment>? Files = null);

/// <summary>
/// Cevaba eklenecek dosya. İçerik Base64 olarak taşınır ve multipart "file[]" alanında gönderilir.
/// </summary>
/// <param name="FileName">Dosya adı (uzantısıyla birlikte).</param>
/// <param name="ContentBase64">Dosya içeriğinin Base64 gösterimi.</param>
/// <param name="ContentType">MIME tipi; boşsa application/octet-stream gönderilir.</param>
public sealed record HepsiburadaAnswerAttachment(
    string FileName,
    string ContentBase64,
    string? ContentType = null);
