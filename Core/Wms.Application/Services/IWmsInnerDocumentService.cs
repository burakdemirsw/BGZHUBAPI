using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Wms.Application.DTOs.Operations;

namespace Wms.Application.Services
{
    /// <summary>
    /// Depo İşlemleri: stok ekleme, stok çıkarma ve depolar arası transfer fişleri (iç fiş, Nebim trInnerHeader / trInnerLine;
    /// WmsInnerHeaders / WmsInnerLines). Fiş kaydedilince tamamlanır ve stok motoruna (<see cref="IWmsStockService"/>) aynı işlemde
    /// yazılır; hareketler fişe <c>ApplicationCode = Inner</c>, <c>ApplicationId = InnerHeaderId</c> ile bağlıdır.
    /// </summary>
    public interface IWmsInnerDocumentService
    {
        Task<IReadOnlyList<WmsInnerWarehouseOption>> GetWarehousesAsync(WmsInnerWarehousesRequest request, CancellationToken cancellationToken = default);

        Task<IReadOnlyList<WmsInnerProcessOption>> GetProcessesAsync(WmsInnerProcessesRequest request, CancellationToken cancellationToken = default);

        Task<WmsInnerItemFindResponse> FindItemAsync(WmsInnerItemFindRequest request, CancellationToken cancellationToken = default);

        Task<IReadOnlyList<WmsInnerDocumentSummary>> GetListAsync(WmsInnerDocumentListRequest request, CancellationToken cancellationToken = default);

        Task<WmsInnerDocumentDetail> GetDetailAsync(WmsInnerDocumentActionRequest request, CancellationToken cancellationToken = default);

        Task<WmsInnerDocumentDetail> CreateAsync(WmsInnerDocumentCreateRequest request, Guid userId, CancellationToken cancellationToken = default);
    }
}
