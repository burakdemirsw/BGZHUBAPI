using System;

namespace Extension.Application.DTOs.MarketplaceQuestions;

// ══════════════════════════════════════════════════════════════
// Soru & Cevap Merkezi: hazır cevaplar (şirketin ortak listesi)
// ══════════════════════════════════════════════════════════════

/// <summary>Hazır cevap.</summary>
/// <param name="Id">dbo.MarketplaceQuestionCannedAnswers.Id</param>
/// <param name="Title">Listede görünen ad.</param>
/// <param name="ShortCode">Cevap alanında "/" ile aranan kısayol (başında "/" olmadan).</param>
/// <param name="Content">Cevaba eklenen metin.</param>
/// <param name="IsActive">Pasif kayıt cevap alanında önerilmez.</param>
/// <param name="CreatedDate">Oluşturulma.</param>
/// <param name="UpdatedDate">Son güncelleme.</param>
public sealed record MarketplaceQuestionCannedAnswerResponse(
    Guid Id,
    string Title,
    string ShortCode,
    string Content,
    bool IsActive,
    DateTime CreatedDate,
    DateTime UpdatedDate);

/// <summary>Hazır cevap ekleme; şirket token'daki kullanıcıdan alınır.</summary>
/// <param name="Title">1-100 karakter.</param>
/// <param name="ShortCode">1-30 karakter; harf, rakam ve tire. Başındaki "/" atılır, küçük harfe çevrilir.</param>
/// <param name="Content">10-2000 karakter (pazaryerlerinin kabul ettiği cevap uzunluğu).</param>
/// <param name="IsActive">Aktif mi.</param>
public sealed record CreateMarketplaceQuestionCannedAnswerRequest(
    string? Title,
    string? ShortCode,
    string? Content,
    bool IsActive);

/// <summary>Hazır cevap güncelleme; alanlar eklemedeki gibi.</summary>
/// <param name="Title">1-100 karakter.</param>
/// <param name="ShortCode">1-30 karakter; harf, rakam ve tire.</param>
/// <param name="Content">10-2000 karakter.</param>
/// <param name="IsActive">Aktif mi.</param>
/// <param name="Id">dbo.MarketplaceQuestionCannedAnswers.Id</param>
public sealed record UpdateMarketplaceQuestionCannedAnswerRequest(
    Guid Id,
    string? Title,
    string? ShortCode,
    string? Content,
    bool IsActive);

/// <summary>Hazır cevap silme.</summary>
/// <param name="Id">dbo.MarketplaceQuestionCannedAnswers.Id</param>
public sealed record MarketplaceQuestionCannedAnswerIdRequest(Guid Id);
