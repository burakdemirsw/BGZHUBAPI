using System;
using System.Threading;
using System.Threading.Tasks;
using Wms.Application.DTOs.OrderImport;

namespace Wms.Application.Services
{
    /// <summary>
    /// Normalize edilmiş bir siparişi WMS tablolarına yazar: müşteri kartı, iletişim ve adresleri,
    /// ürün / renk / beden / varyant / barkod, sipariş başlığı, satırları, satır tutarları,
    /// sipariş adres kopyaları ve kargo bilgisi. Aynı kaynak anahtarı (SourceProvider + SourceOrderKey)
    /// tekrar gelirse güncelleme yapılır; aynı ham içerik (PayloadHash) tekrar gelirse atlanır.
    /// </summary>
    public interface IWmsOrderImportService
    {
        Task<WmsOrderImportResult> ImportAsync(Guid companyId, WmsOrderImportRequest request, Guid? userId, CancellationToken cancellationToken = default);
    }
}
