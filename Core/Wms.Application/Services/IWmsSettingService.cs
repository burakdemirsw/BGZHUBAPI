using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Common;
using Wms.Application.DTOs.Setting;

namespace Wms.Application.Services
{
    /// <summary>
    /// WMS ayarları: kategori (dbo.WmsSettingCategories) → tanım (dbo.WmsSettingDefinitions) →
    /// şirket değeri (dbo.WmsCompanySettings). Ayarın varlığı ve tipi veritabanındadır; servis
    /// yalnızca okur, doğrular ve yazar.
    /// </summary>
    public interface IWmsSettingService
    {
        /// <summary>
        /// Şirketin ayarlarını kategori kırılımıyla, kategori bazında sayfalayarak getirir
        /// (değer yoksa varsayılan). Arama kategori adında ve ayar anahtarlarında çalışır.
        /// </summary>
        Task<PagedResult<WmsSettingCategoryResponse>> GetPagedAsync(PaginationRequest request, CancellationToken cancellationToken = default);

        /// <summary>Tek ayarın şirketteki değeri; şirket satırı yoksa tanımdaki varsayılan.</summary>
        Task<string?> GetValueAsync(Guid companyId, string settingKey, CancellationToken cancellationToken = default);

        /// <summary>
        /// Birden fazla ayarı tek sorguda okur (akış içinde tek tek sorgu atmamak için).
        /// Dönen sözlük istenen her anahtarı içerir; değeri olmayan anahtar varsayılanıyla gelir.
        /// </summary>
        Task<Dictionary<string, string?>> GetValuesAsync(Guid companyId, IReadOnlyCollection<string> settingKeys, CancellationToken cancellationToken = default);

        /// <summary>Şirket değerini yazar; değer boşsa satır silinir ve ayar varsayılanına döner.</summary>
        Task<WmsSettingResponse> UpsertAsync(UpsertWmsCompanySettingRequest request, Guid userId, CancellationToken cancellationToken = default);
    }
}
