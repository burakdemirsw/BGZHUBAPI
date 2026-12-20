using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Wms.Application.DTOs.Operations;

namespace Wms.Application.Services
{
    /// <summary>
    /// RAFTAKİP → Raf Takip raf fişleri (Raf Takip panelindeki raf işlemi fişinin karşılığı): fiş açılır, raf ve ürün okutularak
    /// satır eklenir, "İşlemi Tamamla" ile kapanır. İşlemler <see cref="WmsShelfProcessCatalog"/>'tadır.
    /// </summary>
    /// <remarks>
    /// Stok yalnız stok motorundan değişir. Rafa ekleme / raftan çıkarma / raftan rafa satırı eklenince raf stoğu hemen değişir
    /// ("Depo stoğuna işle" açıksa depo stoğu da), satır silinince geri alınır. Sayım satırı stoğa dokunmaz, işlem tamamlanınca raf
    /// stoğu sayıma eşitlenir. Depolar arası transferde satır ürünü raftan alır, tamamlanınca depo stoğu hedef depoya geçer.
    /// Tamamlanan fiş değişmez.
    /// </remarks>
    public interface IWmsShelfProcessService
    {
        /// <summary>Şirketin aktif depoları (fişin depo / hedef depo seçimi).</summary>
        Task<IReadOnlyList<WmsShelfProcessWarehouseOption>> GetWarehousesAsync(Guid companyId, CancellationToken cancellationToken = default);

        Task<WmsShelfProcessListResponse> GetListAsync(WmsShelfProcessListRequest request, CancellationToken cancellationToken = default);

        /// <summary>Fişin işlem kodu (yetki denetimi için); fiş yoksa <c>null</c>.</summary>
        Task<string?> GetProcessCodeAsync(Guid companyId, Guid processId, CancellationToken cancellationToken = default);

        Task<WmsShelfProcessDetail> GetAsync(WmsShelfProcessGetRequest request, CancellationToken cancellationToken = default);

        Task<WmsShelfProcessDetail> SaveAsync(WmsShelfProcessSaveRequest request, Guid userId, CancellationToken cancellationToken = default);

        Task<WmsShelfProcessDetail> AddLineAsync(WmsShelfProcessAddLineRequest request, Guid userId, CancellationToken cancellationToken = default);

        Task<WmsShelfProcessDetail> AddShelfAsync(WmsShelfProcessAddShelfRequest request, Guid userId, CancellationToken cancellationToken = default);

        Task<WmsShelfProcessDetail> DeleteLineAsync(WmsShelfProcessLineRequest request, Guid userId, CancellationToken cancellationToken = default);

        Task<WmsShelfProcessDetail> CompleteAsync(WmsShelfProcessCompleteRequest request, Guid userId, CancellationToken cancellationToken = default);
    }
}
