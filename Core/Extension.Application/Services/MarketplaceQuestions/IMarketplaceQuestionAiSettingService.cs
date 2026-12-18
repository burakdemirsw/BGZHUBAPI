using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.MarketplaceQuestions;

namespace Extension.Application.Services.MarketplaceQuestions;

/// <summary>
/// Şirketin Soru &amp; Cevap AI ayarı: varsayılan ton ve cevap uzunluğu, pazaryerine göre otomatik cevaplama. Model
/// pazaryerine göre ortaktır (<see cref="IMarketplaceQuestionAiModelMappingService"/>). Şirket her zaman istek yapan
/// kullanıcının şirketidir.
/// </summary>
public interface IMarketplaceQuestionAiSettingService
{
    /// <summary>Kullanıcının şirketinin ayarını döner; kayıt yoksa varsayılanlar (otomatik cevaplama kapalı).</summary>
    Task<MarketplaceQuestionAiSettingsResponse> GetAsync(Guid userId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Kullanıcının şirketinin ayarını kaydeder. Otomatik cevaplama yalnız modeli tanımlı ve cevap gönderilebilen
    /// pazaryerinde açılır; konular yalnızca <see cref="MarketplaceQuestionAiCategories.AutoAnswerable"/> içinden seçilir.
    /// </summary>
    Task<MarketplaceQuestionAiSettingsResponse> SaveAsync(Guid userId, SaveMarketplaceQuestionAiSettingsRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// Ürün Bilgisi ayarı: ürün pazaryerinden okunamadığında (ya da her soruda) bakılan e-ticaret sitesi ve seçilebilecek siteler.
    /// Kayıt yoksa site seçili değildir.
    /// </summary>
    Task<MarketplaceQuestionSiteSettingsResponse> GetSiteAsync(Guid userId, CancellationToken cancellationToken = default);

    /// <summary>Ürün Bilgisi ayarını kaydeder; site şirketin ürün okunabilen sitelerinden biri olmalıdır. Öteki AI ayarları değişmez.</summary>
    Task<MarketplaceQuestionSiteSettingsResponse> SaveSiteAsync(Guid userId, SaveMarketplaceQuestionSiteSettingsRequest request, CancellationToken cancellationToken = default);

    /// <summary>Seçilebilecek aktif AI sağlayıcıları ve aktif modelleri (yalnız Sistem Yöneticisi ekranları).</summary>
    Task<List<MarketplaceQuestionAiProviderOption>> GetModelOptionsAsync(CancellationToken cancellationToken = default);

    /// <summary>Modeli tanımlı bir pazaryerinde otomatik cevaplaması açık şirketler (zamanlanmış iş için).</summary>
    Task<List<Guid>> GetAutoAnswerCompanyIdsAsync(CancellationToken cancellationToken = default);
}
