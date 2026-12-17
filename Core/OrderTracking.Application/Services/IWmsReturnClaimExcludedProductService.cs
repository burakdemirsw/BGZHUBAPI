using System;
using System.Threading;
using System.Threading.Tasks;
using OrderTracking.Application.DTOs.Return;

namespace OrderTracking.Application.Services
{
    /// <summary>
    /// İade talebi açılamayan ürünler (<c>dbo.WmsReturnClaimExcludedProducts</c>). Listesi panel ayarlarının (Ayarlar → İade
    /// Talebi) bir parçasıdır: kullanıcının şirkete erişimini çağıran (<see cref="IWmsOrderTrackingPanelSettingService"/>)
    /// doğrular. İade uygunluğu (<see cref="IOrderTrackingService"/>) eşleşen ürünün iade edilebilir adedini sıfırlar.
    /// </summary>
    public interface IWmsReturnClaimExcludedProductService
    {
        /// <summary>Şirketin listesi; kayıt yoksa boş.</summary>
        Task<WmsReturnClaimExcludedProductsDto> GetAsync(Guid companyId, CancellationToken cancellationToken = default);

        /// <summary>
        /// Listeyi doğrular (sayı ve uzunluk sınırları; boş ve tekrarlanan değerler atılır) ve izlenen bağlama işler: listede
        /// olmayan satır silinir, yeni değer eklenir. Yazma çağıranın SaveChanges'indedir.
        /// </summary>
        Task ApplyAsync(
            Guid userId,
            Guid companyId,
            WmsReturnClaimExcludedProductsDto products,
            CancellationToken cancellationToken = default);
    }
}
