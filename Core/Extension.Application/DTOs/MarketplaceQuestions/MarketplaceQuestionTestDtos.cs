using System;
using System.Collections.Generic;

namespace Extension.Application.DTOs.MarketplaceQuestions;

// ══════════════════════════════════════════════════════════════
// Soru & Cevap Merkezi: Test Alanı — müşteri gibi soru sorup AI cevabını görme.
// Hiçbir şey kaydedilmez, pazaryerine gönderilmez (AI çağrısı yalnız dbo.AiRequestLogs'a yazılır).
// ══════════════════════════════════════════════════════════════

/// <summary>Test sohbetinde daha önce sorulan soru ve AI'ın cevabı (devam sorularını anlamak için).</summary>
public sealed record MarketplaceQuestionTestTurn(string Question, string? Answer);

/// <summary>Test Alanı'ndan soru.</summary>
/// <param name="CompanyExtensionId">Sorunun sorulduğu pazaryeri (şirkete bağlı extension); model ve ürün bilgisi buna göre seçilir.</param>
/// <param name="QuestionText">Müşterinin sorusu.</param>
/// <param name="ProductCode">Pazaryerindeki model kodu (Trendyol'da productMainId); boşsa ürün bilgisi verilmez.</param>
/// <param name="Barcode">Ürün kodu yoksa barkodla aranır.</param>
/// <param name="ProductName">Ekranda görünen ürün adı (isteğe bağlı).</param>
/// <param name="Tone">friendly, formal veya short; boşsa şirketin varsayılan tonu.</param>
/// <param name="History">Bu sohbette önceki sorular ve cevaplar; son 3'ü kullanılır.</param>
/// <param name="AiProviderId">Yalnız bu test için sağlayıcı (ayar değişmez); boşsa pazaryerinin ayarındaki model.</param>
/// <param name="AiModelId">Yalnız bu test için model; boşsa sağlayıcının öncelik sırası.</param>
/// <param name="Length">short, medium veya long; boşsa şirketin varsayılan uzunluğu.</param>
public sealed record TestMarketplaceQuestionAnswerRequest(
    Guid CompanyExtensionId,
    string QuestionText,
    string? ProductCode = null,
    string? Barcode = null,
    string? ProductName = null,
    string? Tone = null,
    List<MarketplaceQuestionTestTurn>? History = null,
    Guid? AiProviderId = null,
    Guid? AiModelId = null,
    string? Length = null);

/// <summary>AI'a giden metin ve AI'ın ham cevabı; yalnız Sistem Yöneticisi'ne döner.</summary>
public sealed record MarketplaceQuestionTestLog(
    string Instructions,
    string Message,
    string? RawResponse,
    string? Model,
    string? ProviderName,
    int? InputTokens,
    int? OutputTokens,
    int? TotalTokens,
    decimal? CostUsd,
    long DurationMs,
    string? Error);

/// <summary>Test sorusunun sonucu.</summary>
/// <param name="AnswerText">AI cevabı; AI çağrısı başarısızsa boş, neden <paramref name="Error"/>'dadır.</param>
/// <param name="Category">AI'ın belirlediği konu (size_recommendation, shipping…).</param>
/// <param name="NeedsReview">Cevap gönderilmeden önce kontrol istiyor mu.</param>
/// <param name="ReviewReason">Kontrol nedeni; kontrol gerekmiyorsa boş.</param>
/// <param name="HasProductInfo">Ürün bilgisi pazaryerinden ya da Ürün Bilgisi ayarındaki siteden alınabildi mi.</param>
/// <param name="Model">Cevabı üreten model.</param>
/// <param name="WouldAutoSend">Bu soru gerçek olsaydı otomatik cevaplamada gönderilir miydi.</param>
/// <param name="AutoSendNote">Gönderilir / gönderilmez kararının nedeni.</param>
/// <param name="ProductContext">AI'a verilen ürün bilgisi (pazaryerinden); alınamadıysa boş.</param>
/// <param name="KnowledgeCount">AI'a verilen aktif bilgi kaynağı sayısı.</param>
/// <param name="Error">AI çağrısı başarısızsa nedeni.</param>
/// <param name="Log">AI'a giden metin ve ham cevap; yalnız Sistem Yöneticisi'ne doludur.</param>
/// <param name="SizeAdvice">Soruda ölçü yazıp beden sorulduysa yapılan beden hesabı; yoksa boş.</param>
/// <param name="SiteProductContext">AI'a verilen sitedeki ürün bilgisi (Ürün Bilgisi ayarı); site okunmadıysa ya da ürün sitede yoksa boş.</param>
public sealed record MarketplaceQuestionTestAnswerResponse(
    string? AnswerText,
    string? Category,
    bool NeedsReview,
    string? ReviewReason,
    bool HasProductInfo,
    string? Model,
    bool WouldAutoSend,
    string AutoSendNote,
    string? ProductContext,
    int KnowledgeCount,
    string? Error,
    MarketplaceQuestionTestLog? Log,
    MarketplaceQuestionSizeAdvice? SizeAdvice = null,
    string? SiteProductContext = null);

/// <summary>Test Alanı'nda seçilebilecek ürün: şirketin sorularında geçen ürünler (son soru tarihine göre).</summary>
public sealed record MarketplaceQuestionTestProductResponse(
    Guid CompanyExtensionId,
    string ProductCode,
    string? ProductName,
    string? Barcode,
    int QuestionCount,
    DateTime LastQuestionDate);
