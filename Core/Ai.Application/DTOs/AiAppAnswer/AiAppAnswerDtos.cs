using System;
using System.Collections.Generic;
using Ai.Application.DTOs.KnowledgeBase;

namespace Ai.Application.DTOs.AiAppAnswer;

/// <summary>Cevap kuralları olan uygulamalar. Yeni uygulama, kuralları cevap üretirken okuyorsa buraya eklenir.</summary>
public static class AiAnswerApps
{
    public static readonly IReadOnlySet<string> All = new HashSet<string>(StringComparer.Ordinal) { KnowledgeBaseApps.AiChat };
}

/// <summary>Ayarların sınırları ve genel ayar hiç kaydedilmemişken geçerli değerler; ekran alanlarını bunlara göre denetler.</summary>
/// <param name="MaxWebSearches">Yazılabilecek en büyük arama sayısı.</param>
/// <param name="MaxWebPages">Yazılabilecek en büyük sayfa sayısı.</param>
/// <param name="MaxCreditsPerQuestion">Yazılabilecek en büyük soru başına kredi.</param>
public sealed record AiAnswerSettingBounds(int MaxWebSearches, int MaxWebPages, decimal MaxCreditsPerQuestion)
{
    public static readonly AiAnswerSettingBounds Default = new(MaxWebSearches: 50, MaxWebPages: 50, MaxCreditsPerQuestion: 1000);

    /// <summary>Arama genel olarak kapalı başlar: açan Sistem Yöneticisi'dir.</summary>
    public static readonly AiAnswerSettingValues InitialGeneral = new(IsWebSearchEnabled: false, MaxWebSearches: 20, MaxWebPages: 20, MaxCreditsPerQuestion: null);
}

/// <summary>Şirketin ayarında boş alan genel ayarın değeridir.</summary>
/// <param name="MaxWebSearches">En yüksek düşünme düzeyinde bir soruda en fazla arama.</param>
/// <param name="MaxWebPages">En yüksek düşünme düzeyinde bir soruda en fazla açılan sayfa.</param>
/// <param name="MaxCreditsPerQuestion">Bir sorunun harcayabileceği en fazla kredi; genelde boşsa sınır yok.</param>
/// <param name="DefaultEffort">Kullanıcı seçmediyse geçerli düşünme düzeyi (AiAnswerEfforts); genelde boşsa modelin kendi seviyesi.</param>
/// <param name="MaxEffort">Seçilebilecek en yüksek düşünme düzeyi; genelde boşsa sınır yok.</param>
/// <param name="IsThinkingEnabled">
/// Model cevaplamadan önce düşünür; genelde boşsa açık. Kapalıyken düşünme düzeyi en fazla
/// <see cref="AiAnswerEfforts.MaxWithoutThinking"/> olur (derin araştırma yapılmaz).
/// </param>
public sealed record AiAnswerSettingValues(
    bool IsWebSearchEnabled,
    int? MaxWebSearches,
    int? MaxWebPages,
    decimal? MaxCreditsPerQuestion,
    string? DefaultEffort = null,
    string? MaxEffort = null,
    bool? IsThinkingEnabled = null);

public sealed record AiAppAnswerSettingsRequest(string AppCode);

/// <summary>
/// Ayarı kaydeder. IsGeneral true ise bütün şirketlerinki (yalnız Sistem Yöneticisi), değilse istek yapan kullanıcının
/// şirketininki (Şirket Yöneticisi / Sistem Yöneticisi). Values boşsa kayıt silinir: şirket genel ayara, genel ilk değerlere döner.
/// </summary>
public sealed record SaveAiAppAnswerSettingsRequest(
    string AppCode,
    bool IsGeneral,
    AiAnswerSettingValues? Values);

/// <param name="CanEditCompany">Kullanıcı şirketinin ayarını değiştirebilir.</param>
/// <param name="IsWebSearchSupported">Uygulamada seçili model internette arayabiliyor.</param>
/// <param name="IsThinkingToggleSupported">Uygulamada seçili modelde düşünme kapatılabiliyor; değilse düşünme ayarı uygulanmaz.</param>
/// <param name="Company">Şirketin kendi ayarı; hiç kaydetmediyse null.</param>
/// <param name="Effective">Şirkette şu an geçerli değerler.</param>
/// <param name="EffortOptions">Geçerli değerlerle soru sorarken seçilebilen düzeyler.</param>
public sealed record AiAppAnswerSettingsResponse(
    string AppCode,
    bool IsSystemAdmin,
    bool CanEditCompany,
    bool IsWebSearchSupported,
    bool IsThinkingToggleSupported,
    AiAnswerSettingValues General,
    AiAnswerSettingValues? Company,
    AiAnswerSettingValues Effective,
    AiAnswerSettingBounds Bounds,
    AiAnswerEffortOptions EffortOptions);

/// <summary>Soru sorarken seçilebilen düşünme düzeyleri.</summary>
/// <param name="IsSupported">Uygulamada seçili modelin düşünme seviyesi ayarlanabiliyor ya da internette arama açık; değilse düzey seçtirilmez.</param>
/// <param name="IsWebSearchEnabled">Şirkette internette arama çalışıyor.</param>
/// <param name="DefaultCode">Kullanıcı seçmediyse geçerli düzey.</param>
/// <param name="Levels">Bütün düzeyler, düşükten yükseğe.</param>
public sealed record AiAnswerEffortOptions(
    bool IsSupported,
    bool IsWebSearchEnabled,
    string DefaultCode,
    IReadOnlyList<AiAnswerEffortLevel> Levels);

/// <param name="IsAllowed">Şirketin ayarında seçilebilir.</param>
/// <param name="MaxWebSearches">Bu düzeyde bir soruda en fazla arama; arama kapalıysa 0.</param>
/// <param name="MaxWebPages">Bu düzeyde bir soruda en fazla açılan sayfa; arama kapalıysa 0.</param>
public sealed record AiAnswerEffortLevel(string Code, bool IsAllowed, bool IsDeepResearch, int MaxWebSearches, int MaxWebPages);

/// <summary>Bir soruya cevap üretilirken geçerli kurallar.</summary>
/// <param name="ModelEffort">Modele gönderilecek düşünme seviyesi; null ise modelin kendi ayarı geçerlidir.</param>
/// <param name="IsWebSearchEnabled">Şirkette açık ve uygulamanın modeli internette arayabiliyor.</param>
/// <param name="MaxWebSearches">Seçilen düzeyde en fazla arama.</param>
/// <param name="MaxWebPages">Seçilen düzeyde en fazla açılan sayfa.</param>
/// <param name="MaxCostUsd">Sorunun harcayabileceği en fazla tutar (soru başına kredinin karşılığı); sınır yoksa null.</param>
/// <param name="IsThinkingEnabled">Model düşünerek cevaplar; şirkette kapalıysa ve model düşünmeyi kapatabiliyorsa false.</param>
public sealed record AiAnswerRules(
    AiAnswerEffort Effort,
    string? ModelEffort,
    bool IsWebSearchEnabled,
    int MaxWebSearches,
    int MaxWebPages,
    decimal? MaxCostUsd,
    bool IsThinkingEnabled = true);
