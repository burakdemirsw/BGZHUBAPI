using System;
using System.Text.RegularExpressions;

namespace Wms.Domain.Entities.Common
{
    /// <summary>
    /// Firma veritabanına taşınmayan, her zaman ana veritabanında (BgzHub) okunan WMS tabloları: yalnız Sipariş Takip
    /// &amp; İade'nin tabloları. Şirketten bağımsız ortak tanımlar (il, para birimi, durum kodları…) firma veritabanındadır.
    /// Üreteçteki (<c>generate-api.py</c> → <c>is_hub</c>) ve firma veritabanını kuran araçtaki (<c>tools/company-db</c>)
    /// kuralla aynı kalır.
    /// </summary>
    public static partial class WmsHubEntities
    {
        [GeneratedRegex("^Wms(ReturnClaim|OrderTracking|BeforeReturn|AfterReturn|OrderShipment)")]
        private static partial Regex OrderTrackingName();

        public static bool Contains(Type entityType) => OrderTrackingName().IsMatch(entityType.Name);
    }
}
