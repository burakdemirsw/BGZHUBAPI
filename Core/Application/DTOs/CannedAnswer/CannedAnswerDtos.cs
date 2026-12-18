#nullable enable

using System;
using System.Collections.Generic;
using Application.DTOs.Billing;

namespace Application.DTOs.CannedAnswer;

/// <summary>
/// Hazır cevap kullanan uygulamalar ve cevabın en kısa uzunluğu. Yeni uygulama buraya ve client'taki CANNED_ANSWER_APPS'e
/// eklenir; ayrı tablo ya da uç açılmaz.
/// </summary>
public static class CannedAnswerApps
{
    private static readonly IReadOnlyDictionary<string, int> ContentMinLengths = new Dictionary<string, int>(StringComparer.Ordinal)
    {
        // Pazaryerlerinin kabul ettiği en kısa cevap
        [AppCodes.MarketplaceQuestions] = 10,
        [AppCodes.StorefrontAssistant] = 1,
        [AppCodes.SocialAssistant] = 1
    };

    /// <summary>Uygulamada hazır cevap kullanılıyor mu.</summary>
    public static bool IsSupported(string? appCode) => appCode is not null && ContentMinLengths.ContainsKey(appCode);

    /// <summary>Uygulamada hazır cevabın en kısa uzunluğu.</summary>
    public static int GetContentMinLength(string appCode) => ContentMinLengths[appCode];
}

/// <summary>Uygulamanın hazır cevapları.</summary>
/// <param name="AppCode">Uygulama (<see cref="CannedAnswerApps"/>).</param>
public sealed record CannedAnswerListRequest(string? AppCode);

/// <summary>Hazır cevap.</summary>
/// <param name="Id">dbo.CannedAnswers.Id</param>
/// <param name="Title">Listede görünen ad.</param>
/// <param name="ShortCode">Cevap alanında "/" ile aranan kısayol (başında "/" olmadan).</param>
/// <param name="Content">Cevaba eklenen metin.</param>
/// <param name="IsActive">Pasif kayıt cevap alanında önerilmez.</param>
/// <param name="CreatedDate">Oluşturulma.</param>
/// <param name="UpdatedDate">Son güncelleme.</param>
public sealed record CannedAnswerResponse(
    Guid Id,
    string Title,
    string ShortCode,
    string Content,
    bool IsActive,
    DateTime CreatedDate,
    DateTime UpdatedDate);

/// <summary>Hazır cevap ekleme; şirket token'daki kullanıcıdan alınır.</summary>
/// <param name="AppCode">Uygulama (<see cref="CannedAnswerApps"/>).</param>
/// <param name="Title">1-100 karakter.</param>
/// <param name="ShortCode">1-30 karakter; harf, rakam ve tire. Başındaki "/" atılır, küçük harfe çevrilir.</param>
/// <param name="Content">En fazla 2000 karakter; en kısa uzunluk uygulamaya göre (<see cref="CannedAnswerApps"/>).</param>
/// <param name="IsActive">Aktif mi.</param>
public sealed record CreateCannedAnswerRequest(
    string? AppCode,
    string? Title,
    string? ShortCode,
    string? Content,
    bool IsActive);

/// <summary>Hazır cevap güncelleme; alanlar eklemedeki gibi. Kaydın uygulaması değişmez.</summary>
/// <param name="Id">dbo.CannedAnswers.Id</param>
/// <param name="Title">1-100 karakter.</param>
/// <param name="ShortCode">1-30 karakter; harf, rakam ve tire.</param>
/// <param name="Content">En fazla 2000 karakter.</param>
/// <param name="IsActive">Aktif mi.</param>
public sealed record UpdateCannedAnswerRequest(
    Guid Id,
    string? Title,
    string? ShortCode,
    string? Content,
    bool IsActive);

/// <summary>Hazır cevap silme.</summary>
/// <param name="Id">dbo.CannedAnswers.Id</param>
public sealed record CannedAnswerIdRequest(Guid Id);
