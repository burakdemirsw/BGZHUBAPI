using System;
using System.Threading;
using System.Threading.Tasks;
using Wms.Application.DTOs.Stock;

namespace Wms.Application.Services
{
    /// <summary>
    /// Stok motoru: stok yalnız buradan değişir. Hareket kaydı (WmsStock / WmsShelfTransactions) ile anlık stok
    /// (WmsWarehouseStock / WmsShelfStock) aynı veritabanı işleminde yazılır; biri yazılıp öteki kalamaz.
    /// </summary>
    /// <remarks>
    /// Eksi stok engellenir: depodan ya da raftan çıkış, deponun <c>PermitNegativeStock</c>'u açık değilse eldeki stoğu
    /// geçemez; rafa yerleştirme rafsız stoğu geçemez. Anlık stok satırı kilitlenerek okunur, aynı ürüne aynı anda gelen iki
    /// çıkış ikisi birden geçemez. Çağıranın açık bir işlemi varsa (belge + stok birlikte) onun içinde çalışır, yoksa kendi
    /// işlemini açar. Bir satır geçmezse hiçbiri yazılmaz.
    /// </remarks>
    public interface IWmsStockService
    {
        /// <summary>Depo stoğunu değiştiren hareketi yazar (raf verilen satırda raf stoğunu da).</summary>
        Task<WmsStockPostResult> PostAsync(WmsStockPostRequest request, Guid? userId, CancellationToken cancellationToken = default);

        /// <summary>Depo stoğunu değiştirmeyen raf hareketini yazar (yerleştirme, raftan alma, raftan rafa).</summary>
        Task<WmsStockPostResult> MoveOnShelvesAsync(WmsShelfMoveRequest request, Guid? userId, CancellationToken cancellationToken = default);
    }
}
