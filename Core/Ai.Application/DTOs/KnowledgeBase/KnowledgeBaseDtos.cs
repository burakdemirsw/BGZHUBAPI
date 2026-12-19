using System;
using System.Collections.Generic;

namespace Ai.Application.DTOs.KnowledgeBase;

/// <summary>
/// Bilgi bankasını kullanan uygulamaların kodu (dbo.Applications.Code). Yeni uygulama bilgi bankasını kullanmaya başlayınca
/// buraya eklenir; listede olmayan uygulamanın kaydı açılmaz.
/// </summary>
public static class KnowledgeBaseApps
{
    /// <summary>AI Sohbet.</summary>
    public const string AiChat = "AI_CHAT";

    /// <summary>Soru &amp; Cevap Merkezi (kayıtları kendi ekranı yönetir: konu, ürün kodu, AI önerisi).</summary>
    public const string MarketplaceQuestions = "MARKETPLACE_QUESTIONS";

    /// <summary>Web Sitesi AI Asistanı (site sohbeti).</summary>
    public const string StorefrontAssistant = "STOREFRONT_ASSISTANT";

    /// <summary>Sosyal Medya AI Asistanı (Instagram, ileride WhatsApp mesajları).</summary>
    public const string SocialAssistant = "SOCIAL_ASSISTANT";

    /// <summary>Kayıt metninin en uzun hâli.</summary>
    public const int ContentMaxLength = 4000;

    /// <summary>Soru &amp; Cevap Merkezi'nde kayıt metninin en uzun hâli (pazaryeri cevabının talimatına girer).</summary>
    public const int MarketplaceQuestionsContentMaxLength = 2000;

    /// <summary>
    /// Uygulamanın ekrandaki adı, Bilgi Bankası ekranının menü adresi (dbo.Menus.Url) ve kayıt metninin sınırı. Bilgi başka
    /// uygulamaya da eklenirken kullanıcının o uygulamanın Bilgi Bankası'nı açabildiğine bu adresle bakılır.
    /// </summary>
    public static readonly IReadOnlyDictionary<string, KnowledgeBaseAppInfo> Info =
        new Dictionary<string, KnowledgeBaseAppInfo>(StringComparer.Ordinal)
        {
            [AiChat] = new("AI Sohbet", "/ai-chat/knowledge", ContentMaxLength),
            [MarketplaceQuestions] = new("Soru & Cevap Merkezi", "/marketplace-questions/knowledge-sources", MarketplaceQuestionsContentMaxLength),
            [StorefrontAssistant] = new("Web Sitesi AI Asistanı", "/storefront/knowledge", ContentMaxLength),
            [SocialAssistant] = new("Sosyal Medya AI Asistanı", "/social-assistant/knowledge", ContentMaxLength),
        };

    public static readonly IReadOnlySet<string> All = new HashSet<string>(Info.Keys, StringComparer.Ordinal);
}

/// <summary>Bilgi Bankası'nı kullanan uygulama: ekrandaki adı, Bilgi Bankası'nın menü adresi, kayıt metninin sınırı.</summary>
public sealed record KnowledgeBaseAppInfo(string Name, string KnowledgeMenuUrl, int ContentMaxLength);

/// <summary>Tipin kullanımı: kaydın AI'da nasıl kullanılacağı.</summary>
public static class KnowledgeBaseUsages
{
    /// <summary>Mağaza / iş bilgisi (kargo, iade, beden tablosu…).</summary>
    public const string Knowledge = "knowledge";

    /// <summary>AI'ın uyacağı talimat (dil, üslup, kurallar).</summary>
    public const string Instruction = "instruction";

    /// <summary>
    /// Platform politikası: Sistem Yöneticisi'nin uygulama için koyduğu kural. Kaydı hep geneldir (bütün şirketler), AI'a
    /// talimat ve bilgilerden önce verilir; çelişirse politika geçerlidir. Şirket kullanıcısı salt okunur görür.
    /// </summary>
    public const string Policy = "policy";

    /// <summary>Geçerli kullanımlar.</summary>
    public static readonly IReadOnlySet<string> All = new HashSet<string>(StringComparer.Ordinal)
    {
        Knowledge, Instruction, Policy
    };

    /// <summary>Kayıtların ekranda ve AI'da sırası: politika, talimat, bilgi.</summary>
    public static int Order(string usage) => usage switch
    {
        Policy => 0,
        Instruction => 1,
        _ => 2
    };
}

/// <summary>Talimatın eklenme koşulları; koşulsuz talimat her zaman eklenir.</summary>
public static class KnowledgeBaseConditions
{
    /// <summary>AI Sohbet: soruya uygun araç bulunamadığında.</summary>
    public const string NoToolMatch = "no_tool";
}

/// <summary>Bir uygulamanın bilgi bankası isteği.</summary>
public sealed record KnowledgeBaseAppRequest(string AppCode);

/// <summary>Tek kayıt isteği (silme).</summary>
public sealed record KnowledgeBaseEntryIdRequest(Guid Id);

/// <summary>
/// Yeni kayıt. Şirket istekten alınmaz, istek yapan kullanıcının şirketidir; <paramref name="IsGeneral"/> true ise
/// kayıt bütün şirketlerde geçer (yalnız Sistem Yöneticisi). Tip boşsa sistem "Bilgi" tipi kullanılır.
/// <paramref name="CopyToAppCodes"/>: bilgi bu uygulamaların Bilgi Bankası'na da ayrı kayıt olarak eklenir
/// (<see cref="Ai.Application.Services.IKnowledgeBaseCopyService"/>).
/// </summary>
public sealed record CreateKnowledgeBaseEntryRequest(
    string AppCode,
    bool IsGeneral,
    Guid? TypeId,
    Guid? ExtensionId,
    string? Title,
    string? Content,
    string? Condition,
    int? SortOrder,
    bool IsActive = true,
    IReadOnlyList<string>? CopyToAppCodes = null);

/// <summary>
/// Kaydın metnini başlıktan AI'a yazdırma isteği ("AI ile Yaz"); hiçbir şey kaydetmez. Tip boşsa kayıt bilgi sayılır.
/// Content doluysa AI onu kullanıcının notu sayar, bilgisini koruyarak tamamlar. Topic: uygulamanın kendi konusu
/// (Soru &amp; Cevap: Kargo, İade…). EntryId: düzenlenen kayıt; AI'a örnek verilen kayıtlardan çıkarılır.
/// </summary>
public sealed record DraftKnowledgeBaseEntryRequest(
    string AppCode,
    Guid? TypeId,
    string? Title,
    string? Content,
    string? Topic,
    Guid? EntryId);

/// <summary>
/// AI'ın yazdığı kayıt metni. AI firmaya özgü bilmediği değerin yerine köşeli parantezle doldurulacak yer bırakır
/// (örn. "[gün sayısı]"); kullanıcı kaydetmeden önce doldurur.
/// </summary>
public sealed record DraftKnowledgeBaseEntryResponse(string Content);

/// <summary>Kaydı günceller; kaydın uygulaması ve genel / şirket kapsamı değişmez.</summary>
public sealed record UpdateKnowledgeBaseEntryRequest(
    Guid Id,
    Guid? TypeId,
    Guid? ExtensionId,
    string? Title,
    string? Content,
    string? Condition,
    int? SortOrder,
    bool IsActive);

/// <summary>
/// Bilgi bankası kaydı. IsGeneral: bütün şirketlerde geçen genel kayıt; CanEdit: istek yapan kullanıcı kaydı
/// değiştirebilir / silebilir mi.
/// </summary>
public sealed record KnowledgeBaseEntryResponse(
    Guid Id,
    string AppCode,
    bool IsGeneral,
    Guid TypeId,
    string TypeName,
    string Usage,
    Guid? ExtensionId,
    string? ExtensionName,
    string Title,
    string Content,
    string? Condition,
    int SortOrder,
    bool IsActive,
    bool CanEdit,
    DateTime CreatedDate,
    DateTime UpdatedDate);

/// <summary>Seçilebilecek tip.</summary>
public sealed record KnowledgeBaseTypeResponse(
    Guid Id,
    string Name,
    string Usage,
    string? Description,
    bool IsActive);

/// <summary>Talimatın eklenme koşulu (ekranda adıyla gösterilir).</summary>
public sealed record KnowledgeBaseConditionResponse(string Code, string Name);

/// <summary>Kaydın bağlanabileceği eklenti.</summary>
public sealed record KnowledgeBaseExtensionResponse(Guid Id, string Name);

/// <summary>Bilgi bankası ekranının seçenekleri ve kullanıcının yetkisi.</summary>
public sealed record KnowledgeBaseMetaResponse(
    bool IsSystemAdmin,
    List<KnowledgeBaseTypeResponse> Types,
    List<KnowledgeBaseConditionResponse> Conditions,
    List<KnowledgeBaseExtensionResponse> Extensions);

/// <summary>Tip listesi isteği; AppCode boşsa bütün uygulamaların tipleri döner.</summary>
public sealed record KnowledgeBaseTypeListRequest(string? AppCode);

/// <summary>
/// Tip yönetimi ekranındaki tip. AppCode: tipin geçtiği uygulama; IsShared: bütün uygulamalarda geçer (AppCode boş); RecordCount: bu tipteki kayıt sayısı
/// (bütün şirketler, tipin geçtiği bütün uygulamalar; silme ve kullanım değişikliği buna bakar), yalnız Sistem Yöneticisi'ne dolu.
/// </summary>
public sealed record KnowledgeBaseTypeDetailResponse(
    Guid Id,
    string Name,
    string Usage,
    string? Description,
    int SortOrder,
    bool IsActive,
    bool IsSystem,
    string? AppCode,
    bool IsShared,
    int? RecordCount,
    DateTime CreatedDate,
    DateTime UpdatedDate);

/// <summary>Tip ekler (yalnız Sistem Yöneticisi). IsShared true ise tip bütün uygulamalarda geçer, AppCode'a bakılmaz.</summary>
public sealed record CreateKnowledgeBaseTypeRequest(
    string? AppCode,
    bool IsShared,
    string? Name,
    string? Usage,
    string? Description,
    int? SortOrder,
    bool IsActive = true);

/// <summary>Tipi günceller (yalnız Sistem Yöneticisi); tipin uygulaması / ortaklığı değişmez.</summary>
public sealed record UpdateKnowledgeBaseTypeRequest(
    Guid Id,
    string? Name,
    string? Usage,
    string? Description,
    int? SortOrder,
    bool IsActive);

/// <summary>Tek tip isteği (silme).</summary>
public sealed record KnowledgeBaseTypeIdRequest(Guid Id);

/// <summary>
/// Uygulamanın AI'a verilen bilgi bankası metninin doluluğu (aktif talimat ve bilgiler; politikalar sayılmaz).
/// UsedLength sınırı aşabilir: sığmayan ExcludedCount kayıt talimata girmez (Web Sitesi AI Asistanı bu bilgileri başlığından
/// bulup gerekince okur).
/// </summary>
public sealed record KnowledgeBaseCapacityResponse(int MaxLength, int UsedLength, int ExcludedCount);

/// <summary>AI'a verilecek aktif kayıt (uygulamanın talimatı / bilgisi).</summary>
public sealed record KnowledgeBasePromptEntry(
    string Usage,
    string Title,
    string Content,
    string? Condition);
