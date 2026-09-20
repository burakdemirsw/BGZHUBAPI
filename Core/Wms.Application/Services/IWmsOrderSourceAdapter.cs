using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Wms.Application.DTOs.OrderImport;

namespace Wms.Application.Services
{
    /// <summary>
    /// Bir sağlayıcının (trendyol, ikas, shopify ...) sipariş listesini WMS aktarım modeline çeviren adaptör.
    /// Sayfalama sağlayıcıya göre sayfa numarası veya cursor olabilir; ikisi de <see cref="WmsOrderSourceCursor"/> ile taşınır.
    /// </summary>
    public interface IWmsOrderSourceAdapter
    {
        /// <summary>ExtensionDefinitions.Code ile aynı (küçük harf).</summary>
        string ProviderCode { get; }

        /// <summary>Sağlayıcının tek istekte kabul ettiği en geniş tarih aralığı; daha geniş pencere parçalanır.</summary>
        TimeSpan MaxWindow { get; }

        Task<WmsOrderSourcePage> FetchAsync(Guid companyId, DateTime windowStart, DateTime windowEnd, WmsOrderSourceCursor cursor, CancellationToken cancellationToken = default);

        /// <summary>Sipariş numarasıyla tek sipariş (paketlere bölünmüşse birden fazla kayıt) getirir.</summary>
        Task<IReadOnlyList<WmsOrderImportRequest>> FetchByOrderNumberAsync(Guid companyId, string orderNumber, CancellationToken cancellationToken = default);
    }

    /// <param name="Page">Sayfa tabanlı sağlayıcılarda sayfa; ilk çağrıda adaptörün başlangıç değeri kullanılır.</param>
    /// <param name="Token">Cursor tabanlı sağlayıcılarda (Shopify) sonraki sayfa imleci.</param>
    public sealed record WmsOrderSourceCursor(int Page = 0, string? Token = null)
    {
        public static readonly WmsOrderSourceCursor Start = new();
    }

    public sealed record WmsOrderSourcePage(
        IReadOnlyList<WmsOrderImportRequest> Orders,
        bool HasMore,
        WmsOrderSourceCursor Next);
}
