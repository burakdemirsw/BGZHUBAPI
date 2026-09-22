using System;
using System.Threading;
using System.Threading.Tasks;
using Wms.Application.DTOs.ItemImport;

namespace Wms.Application.Services
{
    /// <summary>
    /// Normalize edilmiş bir ürün kartını WMS katalog tablolarına yazar: ürün kartı + açıklama, renk, beden,
    /// varyant (görsel) ve barkodlar. Barkod katalogda varsa mevcut kayıt esas alınır; aynı kart tekrar
    /// gelirse eksik varyant/barkod eklenir. Stok ve fiyat aktarılmaz: stoğun kaynağı WMS'tir.
    /// </summary>
    public interface IWmsItemImportService
    {
        Task<WmsItemImportResult> ImportAsync(Guid companyId, WmsItemImportRequest request, Guid? userId, CancellationToken cancellationToken = default);
    }
}
