using System;
using System.Collections.Generic;

namespace Extension.Application.DTOs.MarketplaceQuestions;

// ══════════════════════════════════════════════════════════════
// Soru & Cevap Merkezi: AI cevap taslağı ve cevap gönderme
// ══════════════════════════════════════════════════════════════

/// <summary>AI cevap taslağı isteği.</summary>
/// <param name="QuestionId">dbo.MarketplaceQuestions.Id</param>
/// <param name="Tone">friendly veya formal (eski short: samimi + kısa); boşsa şirketin AI ayarındaki varsayılan ton.</param>
/// <param name="Length">short, medium veya long; boşsa şirketin AI ayarındaki varsayılan uzunluk.</param>
public sealed record MarketplaceQuestionAiDraftRequest(
    Guid QuestionId,
    string? Tone = null,
    string? Length = null);

/// <summary>AI'ın önerdiği cevap; gönderilmeden önce kullanıcı onaylar.</summary>
/// <param name="AnswerText">Müşteriye gidecek taslak metin.</param>
/// <param name="Category">Sorunun konusu (<see cref="MarketplaceQuestionAiCategories"/>).</param>
/// <param name="NeedsReview">Şikâyet, sipariş sorunu, eksik bilgi ya da kural dışı metin varsa true; taslak dikkatle okunmalıdır.</param>
/// <param name="ReviewReason">NeedsReview true ise nedeni.</param>
/// <param name="HasProductInfo">Ürün bilgisi (açıklama, özellik, stok) pazaryerinden ya da Ürün Bilgisi ayarındaki siteden alınabildi mi.</param>
/// <param name="Model">Cevabı üreten model kodu.</param>
/// <param name="SizeAdvice">Müşteri ölçüsünü yazıp beden sorduysa yapılan beden hesabı; yoksa boş.</param>
/// <param name="IsReviewMandatory">
/// Cevap, konuda "Otomatik gönder" seçili olsa da onay bekler: ürün bilgisi ya da mağaza bilgisi alınamadı, metin
/// pazaryeri kuralına uymuyor.
/// </param>
public sealed record MarketplaceQuestionAiDraftResponse(
    string AnswerText,
    string Category,
    bool NeedsReview,
    string? ReviewReason,
    bool HasProductInfo,
    string? Model,
    MarketplaceQuestionSizeAdvice? SizeAdvice = null,
    bool IsReviewMandatory = false);

/// <summary>Cevabı soru pazaryerine gönderme isteği.</summary>
public sealed record SendMarketplaceQuestionAnswerRequest(
    Guid QuestionId,
    string? Text);

/// <summary>Sorunun kayıtlı son AI taslağı (soru detayında döner).</summary>
/// <param name="Status">PENDING_REVIEW, SENT veya FAILED (<see cref="MarketplaceQuestionAiDraftStatuses"/>).</param>
/// <param name="AnswerText">Taslak metin; FAILED ise boş olabilir.</param>
/// <param name="Category">Sorunun konusu.</param>
/// <param name="NeedsReview">Taslak kontrol istiyor mu.</param>
/// <param name="ReviewReason">Kontrol nedeni.</param>
/// <param name="HasProductInfo">Ürün bilgisi alınabildi mi.</param>
/// <param name="Model">Taslağı üreten model kodu.</param>
/// <param name="IsAutoSent">Cevap otomatik cevaplama işiyle, kullanıcı onayı olmadan gönderildi.</param>
/// <param name="SentDate">Gönderim zamanı (UTC).</param>
/// <param name="ErrorMessage">FAILED ise hata.</param>
/// <param name="CreatedDate">Taslağın üretildiği zaman (UTC).</param>
/// <param name="IsTestMode">Otomatik cevaplama bu cevabı gönderecekti; pazaryerinde test modu açık olduğu için gönderilmedi.</param>
public sealed record MarketplaceQuestionAiDraftInfo(
    string Status,
    string AnswerText,
    string Category,
    bool NeedsReview,
    string? ReviewReason,
    bool HasProductInfo,
    string? Model,
    bool IsAutoSent,
    DateTime? SentDate,
    string? ErrorMessage,
    DateTime CreatedDate,
    bool IsTestMode = false);

/// <summary>dbo.MarketplaceQuestionAiDrafts.Status değerleri.</summary>
public static class MarketplaceQuestionAiDraftStatuses
{
    /// <summary>Taslak hazır, kullanıcı kontrol edip gönderecek.</summary>
    public const string PendingReview = "PENDING_REVIEW";

    /// <summary>Cevap pazaryerine gönderildi.</summary>
    public const string Sent = "SENT";

    /// <summary>Taslak üretilemedi ya da gönderilemedi; otomatik iş yeniden denemez.</summary>
    public const string Failed = "FAILED";
}

/// <summary>AI'ın sorulara verdiği konu kodları.</summary>
public static class MarketplaceQuestionAiCategories
{
    public const string SizeRecommendation = "size_recommendation";
    public const string Measurement = "measurement";
    public const string Stock = "stock";
    public const string ProductInfo = "product_info";
    public const string Shipping = "shipping";
    public const string Price = "price";
    public const string OrderIssue = "order_issue";
    public const string Complaint = "complaint";
    public const string Other = "other";

    /// <summary>
    /// Otomatik gönderilebilecek konular. Sipariş sorunu, şikâyet ve diğer her zaman kullanıcı kontrolüne kalır.
    /// </summary>
    public static readonly IReadOnlyList<string> AutoAnswerable =
        [SizeRecommendation, Measurement, Stock, ProductInfo, Shipping, Price];
}

// ══════════════════════════════════════════════════════════════
// Soru & Cevap AI ayarı (şirket bazında)
// ══════════════════════════════════════════════════════════════

/// <summary>
/// Şirketin Soru &amp; Cevap AI ayarı: varsayılan ton ve uzunluk, pazaryerine göre otomatik cevaplama. Model pazaryerine
/// göre ortaktır ve Sistem Yöneticisi'nin eşleştirmesindedir; mağaza bilgileri ve AI talimatı Bilgi Kaynakları'ndadır.
/// Kayıt yoksa varsayılanlar döner (IsConfigured false, otomatik cevaplama kapalı).
/// </summary>
/// <param name="IsConfigured">Şirket için varsayılan ayar kaydı var mı.</param>
/// <param name="DefaultTone">friendly veya formal.</param>
/// <param name="DefaultLength">Varsayılan cevap uzunluğu: short, medium veya long.</param>
/// <param name="Channels">Şirkete bağlı, soru aktarımı desteklenen pazaryerleri ve ayarları.</param>
/// <param name="AutoAnswerIntervalMinutes">Otomatik cevaplama işinin çalışma aralığı (dakika, iş tanımından).</param>
/// <param name="IsAutoAnswerJobEnabled">Otomatik cevaplama işi sistemde açık mı (dbo.BackgroundJobs); kapalıysa pazaryeri ayarı açık olsa da çalışmaz.</param>
/// <param name="FixedInstructions">Talimatın sonuna her zaman eklenen, değiştirilemeyen bölüm (kayıtlı ton, uzunluk ve cevap sonu metniyle; JSON çıktı biçimi).</param>
/// <param name="AnswerFooter">AI'ın yazdığı her cevabın sonuna olduğu gibi eklenen metin (imza, teşekkür); boşsa eklenmez.</param>
/// <param name="AnswerFooterMaxLength">Cevap sonu metninin en fazla uzunluğu.</param>
/// <param name="AddFooterToManualAnswers">Cevap sonu metni panelden gönderilen her cevaba (elle yazılan dahil) da eklenir.</param>
/// <param name="IsComplaintRecordEnabled">AI soruda gördüğü şikâyeti Müşteri Şikâyetleri'ne kaydeder (kayıt yoksa açık).</param>
public sealed record MarketplaceQuestionAiSettingsResponse(
    bool IsConfigured,
    string DefaultTone,
    string DefaultLength,
    List<MarketplaceQuestionAiChannelSettingResponse> Channels,
    int AutoAnswerIntervalMinutes,
    bool IsAutoAnswerJobEnabled,
    string FixedInstructions,
    string? AnswerFooter = null,
    int AnswerFooterMaxLength = 0,
    bool AddFooterToManualAnswers = false,
    bool IsComplaintRecordEnabled = true);

/// <summary>Bir pazaryerinin Soru &amp; Cevap AI ayarı.</summary>
/// <param name="CompanyExtensionId">dbo.CompanyExtensions.Id (kaydetmede pazaryerini belirtir).</param>
/// <param name="ProviderCode">Pazaryeri kodu (trendyol, hepsiburada).</param>
/// <param name="ProviderName">Pazaryeri adı.</param>
/// <param name="ProviderPhotoUrl">Pazaryeri logosu.</param>
/// <param name="IsCompanyEnabled">Pazaryeri şirkette aktif mi.</param>
/// <param name="CanSendAnswer">Bu pazaryerine panelden cevap gönderilebiliyor mu; değilse otomatik cevaplama açılamaz.</param>
/// <param name="HasAiModel">Kullanılabilir AI modeli var mı (pazaryerine eşleştirilen ya da uygulamanın modeli); değilse AI ile cevaplama ve otomatik cevaplama çalışmaz.</param>
/// <param name="IsAutoAnswerEnabled">Otomatik cevaplama açık mı.</param>
/// <param name="AutoAnswerCategories">Otomatik gönderilebilecek konular.</param>
/// <param name="IsTestMode">Test modu: otomatik cevaplama cevapları üretir ama pazaryerine göndermez, taslak olarak bekletir.</param>
/// <param name="PendingTestDraftCount">Test modunda hazırlanıp gönderilmeyi bekleyen, hâlâ cevaplanabilir soru sayısı.</param>
/// <param name="AlwaysSendCategories">AI emin olmasa da cevabı gönderilecek konular (AutoAnswerCategories içinden).</param>
public sealed record MarketplaceQuestionAiChannelSettingResponse(
    Guid CompanyExtensionId,
    string ProviderCode,
    string ProviderName,
    string? ProviderPhotoUrl,
    bool IsCompanyEnabled,
    bool CanSendAnswer,
    bool HasAiModel,
    bool IsAutoAnswerEnabled,
    List<string> AutoAnswerCategories,
    bool IsTestMode = false,
    int PendingTestDraftCount = 0,
    List<string>? AlwaysSendCategories = null);

/// <summary>
/// Bir pazaryerinde test modunda hazırlanan cevapları pazaryerine gönderme isteği (test modu kapatılırken). Şirket
/// token'daki kullanıcıdan alınır; bir istekte en fazla 20 cevap (son tarihi en yakın önce) gönderilir, kalan için
/// yeniden çağrılır (<see cref="MarketplaceQuestionTestDraftSendResult.Remaining"/>).
/// </summary>
/// <param name="CompanyExtensionId">Kullanıcının şirketine ait pazaryeri kaydı.</param>
public sealed record SendMarketplaceQuestionTestDraftsRequest(Guid CompanyExtensionId);

/// <summary>Test cevaplarını gönderme turunun sonucu.</summary>
/// <param name="Sent">Pazaryerine gönderilen cevap sayısı.</param>
/// <param name="Failed">Gönderilemeyen (pazaryeri reddetti, soru başka yerden cevaplanmış) cevap sayısı; taslak hata olarak işaretlenir.</param>
/// <param name="Remaining">Gönderilmeyi bekleyen test cevabı sayısı (bu turdan sonra).</param>
public sealed record MarketplaceQuestionTestDraftSendResult(
    int Sent,
    int Failed,
    int Remaining);

/// <summary>Şirketin Soru &amp; Cevap AI ayarını kaydetme isteği. Şirket token'daki kullanıcıdan alınır.</summary>
/// <param name="DefaultTone">friendly veya formal (eski short: samimi + kısa).</param>
/// <param name="Channels">Pazaryeri ayarları; listede olmayan pazaryerinin ayarı değişmez.</param>
/// <param name="DefaultLength">short, medium veya long; boşsa kayıtlı değer korunur (yoksa medium).</param>
/// <param name="AnswerFooter">
/// AI cevabının sonuna eklenecek metin; boş metin ("") kaldırır, gönderilmezse (null) kayıtlı değer korunur. Satır sonları
/// tek boşluk olur; bağlantı, e-posta ve telefon kabul edilmez (pazaryeri reddeder).
/// </param>
/// <param name="AddFooterToManualAnswers">Metin elle yazılan cevaplara da eklensin mi; gönderilmezse kayıtlı değer korunur.</param>
/// <param name="IsComplaintRecordEnabled">AI soruda gördüğü şikâyeti Müşteri Şikâyetleri'ne kaydetsin mi; gönderilmezse kayıtlı değer korunur.</param>
public sealed record SaveMarketplaceQuestionAiSettingsRequest(
    string? DefaultTone,
    List<SaveMarketplaceQuestionAiChannelSettingRequest>? Channels,
    string? DefaultLength = null,
    string? AnswerFooter = null,
    bool? AddFooterToManualAnswers = null,
    bool? IsComplaintRecordEnabled = null);

/// <summary>Bir pazaryerinin ayarını kaydetme isteği.</summary>
/// <param name="CompanyExtensionId">Kullanıcının şirketine ait pazaryeri kaydı.</param>
/// <param name="IsAutoAnswerEnabled">Otomatik cevaplama açık mı; pazaryerine AI modeli eşleştirilmemişse açılamaz.</param>
/// <param name="AutoAnswerCategories">
/// Otomatik gönderilebilecek konular (<see cref="MarketplaceQuestionAiCategories.AutoAnswerable"/> içinden). Boşsa AI
/// cevapları yalnız hazırlar, hepsi onay bekler.
/// </param>
/// <param name="IsTestMode">Test modu (cevap üretilir, pazaryerine gönderilmez); boşsa kayıtlı değer korunur (yoksa kapalı).</param>
/// <param name="AlwaysSendCategories">
/// AI emin olmasa da cevabı gönderilecek konular; AutoAnswerCategories'te olmayan konu yok sayılır. Gönderilmezse kayıtlı
/// değer korunur.
/// </param>
public sealed record SaveMarketplaceQuestionAiChannelSettingRequest(
    Guid CompanyExtensionId,
    bool IsAutoAnswerEnabled,
    List<string>? AutoAnswerCategories,
    bool? IsTestMode = null,
    List<string>? AlwaysSendCategories = null);

// ══════════════════════════════════════════════════════════════
// Pazaryeri başına AI modeli (tüm şirketler için ortak; yalnız Sistem Yöneticisi)
// ══════════════════════════════════════════════════════════════

/// <summary>Soru aktarımı desteklenen bir pazaryeri ve eşleştirilen AI modeli.</summary>
/// <param name="ExtensionId">dbo.ExtensionDefinitions.Id (kaydetmede pazaryerini belirtir).</param>
/// <param name="ProviderCode">Pazaryeri kodu.</param>
/// <param name="ProviderName">Pazaryeri adı.</param>
/// <param name="ProviderPhotoUrl">Pazaryeri logosu.</param>
/// <param name="AiProviderId">Eşleştirilen sağlayıcı; boşsa eşleştirme yok (AI kullanılamaz).</param>
/// <param name="AiModelId">Eşleştirilen model; boşsa sağlayıcının öncelik sırası.</param>
/// <param name="CompanyCount">Bu pazaryerini kullanan şirket sayısı.</param>
/// <param name="AutoAnswerCompanyCount">Bu pazaryerinde otomatik cevaplaması açık şirket sayısı.</param>
/// <param name="UpdatedDate">Eşleştirmenin son güncellemesi (UTC); eşleştirme yoksa boş.</param>
public sealed record MarketplaceQuestionAiModelMappingResponse(
    Guid ExtensionId,
    string ProviderCode,
    string ProviderName,
    string? ProviderPhotoUrl,
    Guid? AiProviderId,
    Guid? AiModelId,
    int CompanyCount,
    int AutoAnswerCompanyCount,
    DateTime? UpdatedDate);

/// <summary>Bir pazaryerinin AI modelini kaydetme isteği (yalnız Sistem Yöneticisi).</summary>
/// <param name="ExtensionId">Soru aktarımı desteklenen pazaryeri.</param>
/// <param name="AiProviderId">Aktif sağlayıcı; boşsa eşleştirme kaldırılır (o pazaryerinde AI kullanılamaz).</param>
/// <param name="AiModelId">Sağlayıcının aktif modeli; boşsa sağlayıcının öncelik sırası.</param>
public sealed record SaveMarketplaceQuestionAiModelMappingRequest(
    Guid ExtensionId,
    Guid? AiProviderId,
    Guid? AiModelId);

/// <summary>Seçilebilecek aktif AI sağlayıcısı ve aktif modelleri.</summary>
/// <param name="Id">dbo.AiProviders.Id</param>
/// <param name="Name">Sağlayıcı adı.</param>
/// <param name="Models">Sağlayıcının aktif modelleri, öncelik sırasıyla.</param>
public sealed record MarketplaceQuestionAiProviderOption(
    Guid Id,
    string Name,
    List<MarketplaceQuestionAiModelOption> Models);

/// <summary>Seçilebilecek AI modeli.</summary>
/// <param name="Id">dbo.AiModels.Id</param>
/// <param name="ModelCode">Model kodu (ör. gpt-4.1-mini).</param>
/// <param name="InputPrice">1M giriş token'ı başına USD (tanımlıysa).</param>
/// <param name="OutputPrice">1M çıkış token'ı başına USD (tanımlıysa).</param>
public sealed record MarketplaceQuestionAiModelOption(
    Guid Id,
    string ModelCode,
    decimal? InputPrice,
    decimal? OutputPrice);

/// <summary>Bir şirket için otomatik cevaplama turunun sonucu.</summary>
/// <param name="Processed">Taslak üretilen soru sayısı.</param>
/// <param name="Sent">Otomatik gönderilen cevap sayısı.</param>
/// <param name="PendingReview">Kontrol için bekletilen taslak sayısı (test modunda gönderilmeyenler dahil).</param>
/// <param name="Failed">Taslağı ya da gönderimi hata veren soru sayısı.</param>
/// <param name="TestMode">Gönderilecekken test modu yüzünden gönderilmeyen cevap sayısı.</param>
public sealed record MarketplaceQuestionAutoAnswerResult(
    int Processed,
    int Sent,
    int PendingReview,
    int Failed,
    int TestMode = 0);
