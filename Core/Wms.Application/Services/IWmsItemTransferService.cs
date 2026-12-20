using System.Threading;
using System.Threading.Tasks;
using Wms.Application.DTOs.ItemTransfer;

namespace Wms.Application.Services
{
    /// <summary>
    /// RAFTAKİP → Ürünler → Ürün Aktarımları: siteden gelen ürünlerin son aktarımı (aktarıldı / uyarıyla / aktarılamadı) ve aktarım
    /// servisinin çalışmaları. Yalnız okur; kayıtları ürün aktarımı yazar.
    /// </summary>
    public interface IWmsItemTransferService
    {
        Task<WmsItemTransferSummary> GetSummaryAsync(WmsItemTransferSummaryRequest request, CancellationToken cancellationToken = default);

        Task<WmsItemTransferPage> GetPagedAsync(WmsItemTransferQuery query, CancellationToken cancellationToken = default);

        Task<WmsItemTransferRunPage> GetRunsAsync(WmsItemTransferRunQuery query, CancellationToken cancellationToken = default);
    }
}
