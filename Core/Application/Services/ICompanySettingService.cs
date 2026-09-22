using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Application.DTOs.Company;

namespace Application.Services
{
    /// <summary>
    /// Şirket ayarları: kategoriler (dbo.CompanySettingCategories), ayar tanımları (dbo.CompanySettingDefinitions)
    /// ve şirket değerleri (dbo.CompanySettings). Değer çözümleme sırası: şirket değeri → tanımın varsayılanı.
    /// </summary>
    public interface ICompanySettingService
    {
        /// <summary>Tüm kategorileri, bağlı tanım sayısıyla sıralı döner.</summary>
        Task<List<CompanySettingCategoryResponse>> GetCategoriesAsync();

        /// <summary>Kategori açar; kod küçük harfe çevrilir ve tekil olmalıdır.</summary>
        Task<CompanySettingCategoryResponse> CreateCategoryAsync(CreateCompanySettingCategoryRequest request);

        /// <summary>Kategori adını, açıklamasını, sırasını ve aktifliğini günceller.</summary>
        Task UpdateCategoryAsync(Guid id, UpdateCompanySettingCategoryRequest request);

        /// <summary>Kategoriyi siler; bağlı tanımı varsa silinmez.</summary>
        Task DeleteCategoryAsync(Guid id);

        /// <summary>Ayar tanımlarını döner; kategori kodu verilirse yalnızca o kategori.</summary>
        Task<List<CompanySettingDefinitionResponse>> GetDefinitionsAsync(string? categoryCode);

        /// <summary>Anahtarla tek tanım döner.</summary>
        Task<CompanySettingDefinitionResponse> GetDefinitionAsync(string key);

        /// <summary>Tanım açar; varsayılan ve sınırlar veri tipine göre doğrulanır.</summary>
        Task<CompanySettingDefinitionResponse> CreateDefinitionAsync(CreateCompanySettingDefinitionRequest request);

        /// <summary>Tanımı günceller; anahtar ve veri tipi değişmez.</summary>
        Task UpdateDefinitionAsync(string key, UpdateCompanySettingDefinitionRequest request);

        /// <summary>Tanımı siler; şirketlerin bu tanıma verdiği değerler de silinir.</summary>
        Task DeleteDefinitionAsync(string key);

        /// <summary>Şirketin ayar ekranı: aktif kategoriler altında aktif tanımlar, şirket değeri ve geçerli değerle.</summary>
        Task<CompanySettingsResponse> GetByCompanyIdAsync(Guid companyId);

        /// <summary>Şirket değerlerini yazar; boş değer şirket değerini siler (varsayılana döner).</summary>
        Task<CompanySettingsResponse> UpdateByCompanyIdAsync(Guid companyId, UpdateCompanySettingsRequest request);

        /// <summary>Runtime okuması: şirketin aktif ayarlarının geçerli değerleri, anahtar bazında.</summary>
        Task<CompanySettingValues> GetValuesAsync(Guid companyId);
    }
}
