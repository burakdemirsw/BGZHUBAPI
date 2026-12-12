using System;
using System.Collections.Generic;

namespace Extension.Application.DTOs.MarketplaceQuestions;

// ══════════════════════════════════════════════════════════════
// Soru & Cevap AI: bilgi kaynakları (şirket bazında)
// ══════════════════════════════════════════════════════════════

/// <summary>Bilgi kaynağı konuları.</summary>
public static class MarketplaceQuestionKnowledgeCategories
{
    public const string Shipping = "shipping";
    public const string Return = "return";
    public const string Size = "size";
    public const string Product = "product";
    public const string Campaign = "campaign";
    public const string General = "general";

    /// <summary>Geçerli konular, ekrandaki sırayla.</summary>
    public static readonly IReadOnlyList<string> All = [Shipping, Return, Size, Product, Campaign, General];
}

/// <summary>Bilgi kaynağı tipinin AI'da kullanımı.</summary>
public static class MarketplaceQuestionKnowledgeUsages
{
    /// <summary>AI'a mağaza bilgisi olarak verilir (kargo, iade, beden kuralı, imza…).</summary>
    public const string Knowledge = "knowledge";

    /// <summary>AI talimatının bir bölümü; aktif bölümler sırayla birleşir. Yalnız Sistem Yöneticisi değiştirir.</summary>
    public const string Instruction = "instruction";

    /// <summary>Geçerli kullanımlar.</summary>
    public static readonly IReadOnlyList<string> All = [Knowledge, Instruction];
}

/// <summary>AI talimatının bir bölümü: başlık (talimatta büyük harfle) ve içerik.</summary>
/// <param name="Title">Bölüm başlığı.</param>
/// <param name="Content">Bölüm metni.</param>
public sealed record MarketplaceQuestionInstructionSection(string Title, string Content);

/// <summary>
/// Soru &amp; Cevap ekranlarındaki yetki: talimat bölümleri, bilgi kaynağı tipleri, pazaryeri modelleri ve testte model
/// seçimi yalnız Sistem Yöneticisi (API de bunu zorlar; ekran yalnız düğmeleri gizler).
/// </summary>
/// <param name="IsSystemAdmin">Kullanıcı Sistem Yöneticisi mi.</param>
public sealed record MarketplaceQuestionAccessResponse(bool IsSystemAdmin);

/// <summary>Bilgi kaynağı tipi (tüm şirketler için ortak liste).</summary>
/// <param name="Id">dbo.MarketplaceQuestionKnowledgeTypes.Id</param>
/// <param name="Name">Ekrandaki ad.</param>
/// <param name="Usage">AI'da kullanımı (<see cref="MarketplaceQuestionKnowledgeUsages"/>).</param>
/// <param name="Description">Açıklama.</param>
/// <param name="SortOrder">Listedeki sıra.</param>
/// <param name="IsActive">Pasif tip yeni kayıtta seçilemez, kayıtları AI'a verilmez.</param>
/// <param name="IsSystem">Sistem tipi: silinmez, kullanımı değişmez, pasif yapılamaz.</param>
/// <param name="RecordCount">Tüm şirketlerde bu tipteki kayıt sayısı; yalnız Sistem Yöneticisi'ne dolu.</param>
/// <param name="CreatedDate">Oluşturulma (UTC).</param>
/// <param name="UpdatedDate">Son güncelleme (UTC).</param>
public sealed record MarketplaceQuestionKnowledgeTypeResponse(
    Guid Id,
    string Name,
    string Usage,
    string? Description,
    int SortOrder,
    bool IsActive,
    bool IsSystem,
    int? RecordCount,
    DateTime CreatedDate,
    DateTime UpdatedDate);

/// <summary>Bilgi kaynağı tipi ekleme isteği (yalnız Sistem Yöneticisi).</summary>
/// <param name="Name">En fazla 100 karakter, benzersiz.</param>
/// <param name="Usage">knowledge veya instruction.</param>
/// <param name="Description">En fazla 500 karakter.</param>
/// <param name="SortOrder">0-99999; boşsa en sona.</param>
/// <param name="IsActive">Aktif mi.</param>
public sealed record CreateMarketplaceQuestionKnowledgeTypeRequest(
    string? Name,
    string? Usage,
    string? Description,
    int? SortOrder,
    bool IsActive);

/// <summary>Bilgi kaynağı tipi güncelleme isteği (yalnız Sistem Yöneticisi).</summary>
/// <param name="Id">Güncellenecek tip.</param>
/// <param name="Name">En fazla 100 karakter, benzersiz.</param>
/// <param name="Usage">knowledge veya instruction; kaydı olan ya da sistem tipinde değişmez.</param>
/// <param name="Description">En fazla 500 karakter.</param>
/// <param name="SortOrder">0-99999; boşsa korunur.</param>
/// <param name="IsActive">Sistem tipi pasif yapılamaz.</param>
public sealed record UpdateMarketplaceQuestionKnowledgeTypeRequest(
    Guid Id,
    string? Name,
    string? Usage,
    string? Description,
    int? SortOrder,
    bool IsActive);

/// <summary>Tek tip üzerinde işlem (silme).</summary>
/// <param name="Id">dbo.MarketplaceQuestionKnowledgeTypes.Id</param>
public sealed record MarketplaceQuestionKnowledgeTypeIdRequest(Guid Id);

/// <summary>Bilgi kaynağı.</summary>
/// <param name="Id">dbo.MarketplaceQuestionKnowledgeSources.Id</param>
/// <param name="Title">Kısa başlık.</param>
/// <param name="Content">AI'a verilen bilgi metni.</param>
/// <param name="Category">Konu (<see cref="MarketplaceQuestionKnowledgeCategories"/>).</param>
/// <param name="ProductCode">Doluysa yalnız bu ürünün sorularında kullanılır.</param>
/// <param name="IsActive">Aktifse cevap taslaklarında kullanılır.</param>
/// <param name="IsAiSuggested">AI'ın geçmiş soru-cevaplardan önerdiği kaynak.</param>
/// <param name="CreatedDate">Oluşturulma (UTC).</param>
/// <param name="UpdatedDate">Son güncelleme (UTC).</param>
/// <param name="TypeId">Tip (dbo.MarketplaceQuestionKnowledgeTypes.Id).</param>
/// <param name="TypeName">Tipin adı.</param>
/// <param name="Usage">Tipin AI'da kullanımı (<see cref="MarketplaceQuestionKnowledgeUsages"/>).</param>
/// <param name="SortOrder">Talimat bölümünün sırası.</param>
public sealed record MarketplaceQuestionKnowledgeSourceResponse(
    Guid Id,
    string Title,
    string Content,
    string Category,
    string? ProductCode,
    bool IsActive,
    bool IsAiSuggested,
    DateTime CreatedDate,
    DateTime UpdatedDate,
    Guid TypeId,
    string TypeName,
    string Usage,
    int SortOrder);

/// <summary>Bilgi kaynağı oluşturma isteği; şirket token'daki kullanıcıdan alınır.</summary>
/// <param name="Title">En fazla 200 karakter.</param>
/// <param name="Content">En fazla 2000 karakter.</param>
/// <param name="Category">Konu (<see cref="MarketplaceQuestionKnowledgeCategories"/>).</param>
/// <param name="ProductCode">Boşsa tüm sorularda geçerli.</param>
/// <param name="IsActive">Aktif mi.</param>
/// <param name="TypeId">Aktif tip; boşsa "Bilgi". Talimat kullanımlı tip yalnız Sistem Yöneticisi (konu ve ürün kodu yok sayılır).</param>
/// <param name="SortOrder">Talimat bölümünün sırası; boşsa en sona.</param>
public sealed record CreateMarketplaceQuestionKnowledgeSourceRequest(
    string? Title,
    string? Content,
    string? Category,
    string? ProductCode,
    bool IsActive,
    Guid? TypeId = null,
    int? SortOrder = null);

/// <summary>Bilgi kaynağı güncelleme isteği.</summary>
/// <param name="Id">Güncellenecek kaynak.</param>
/// <param name="Title">En fazla 200 karakter.</param>
/// <param name="Content">En fazla 2000 karakter.</param>
/// <param name="Category">Konu (<see cref="MarketplaceQuestionKnowledgeCategories"/>).</param>
/// <param name="ProductCode">Boşsa tüm sorularda geçerli.</param>
/// <param name="IsActive">Aktif mi; AI önerisini aktif etmek onu onaylamaktır.</param>
/// <param name="TypeId">Boşsa kaydın tipi korunur; talimat kaydı ya da talimata çevirme yalnız Sistem Yöneticisi.</param>
/// <param name="SortOrder">Talimat bölümünün sırası; boşsa korunur.</param>
public sealed record UpdateMarketplaceQuestionKnowledgeSourceRequest(
    Guid Id,
    string? Title,
    string? Content,
    string? Category,
    string? ProductCode,
    bool IsActive,
    Guid? TypeId = null,
    int? SortOrder = null);

/// <summary>Tek bilgi kaynağı üzerinde işlem (silme).</summary>
/// <param name="Id">dbo.MarketplaceQuestionKnowledgeSources.Id</param>
public sealed record MarketplaceQuestionKnowledgeSourceIdRequest(Guid Id);

/// <summary>AI ile bilgi kaynağı önerme isteği.</summary>
/// <param name="LookbackDays">Kaç günlük cevaplanmış soru incelensin (7-365, varsayılan 90).</param>
public sealed record GenerateMarketplaceQuestionKnowledgeRequest(int? LookbackDays = null);

/// <summary>AI ile bilgi kaynağı önerme sonucu.</summary>
/// <param name="AnalyzedCount">İncelenen soru-cevap sayısı.</param>
/// <param name="Created">Eklenen öneriler (pasif; kullanıcı aktif edince kullanılır).</param>
/// <param name="Model">Önerileri üreten model.</param>
public sealed record GenerateMarketplaceQuestionKnowledgeResponse(
    int AnalyzedCount,
    List<MarketplaceQuestionKnowledgeSourceResponse> Created,
    string? Model);

/// <summary>Soru-cevap AI'ı için çözülmüş model: sağlayıcı, sırayla denenecek model kodları, log için asistan.</summary>
/// <param name="ProviderId">dbo.AiProviders.Id</param>
/// <param name="ProviderName">Sağlayıcı adı.</param>
/// <param name="ModelCodes">Sırayla denenecek model kodları.</param>
/// <param name="AssistantId">Log için asistan (pazaryeri modelinde boş).</param>
public sealed record MarketplaceQuestionAiModelSelection(
    Guid ProviderId,
    string? ProviderName,
    IReadOnlyList<string> ModelCodes,
    Guid? AssistantId);
