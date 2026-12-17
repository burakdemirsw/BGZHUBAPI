using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace Wms.Domain.Entities.Common
{
    /// <summary>
    /// Firma veritabanına taşınmayan, her zaman ana veritabanında (BgzHub) okunan WMS tabloları:
    /// Sipariş Takip &amp; İade'nin tabloları ve şirketten bağımsız ortak tanımlar (<c>CompanyId</c>'si olmayan, belge alt
    /// satırı da olmayan tablolar). Üreteçteki (<c>generate-api.py</c> → <c>is_hub</c>) ve firma veritabanını kuran araçtaki
    /// (<c>tools/company-db</c>) kuralla aynı kalır.
    /// </summary>
    public static partial class WmsHubEntities
    {
        /// <summary>CompanyId'si olmayan belge alt satırları: şirketleri üst belgeden gelir, firma veritabanındadır.</summary>
        private static readonly HashSet<Type> DocumentChildren =
        [
            typeof(WmsOrderPostalAddress),
            typeof(WmsOrderLineCurrency),
            typeof(WmsInvoicePostalAddress),
            typeof(WmsInvoiceLineCurrency),
            typeof(WmsShipmentPostalAddress),
            typeof(WmsCreditCardPaymentLineCurrency),
            typeof(WmsCashTransactionLineCurrency),
            typeof(WmsBankTransactionLineCurrency),
            typeof(WmsDebitLineCurrency),
            typeof(WmsPaymentLineCurrency),
            typeof(WmsCurrAccBookCurrency)
        ];

        [GeneratedRegex("^Wms(ReturnClaim|OrderTracking|BeforeReturn|AfterReturn|OrderShipment)")]
        private static partial Regex OrderTrackingName();

        public static bool Contains(Type entityType) =>
            OrderTrackingName().IsMatch(entityType.Name)
            || (entityType.GetProperty("CompanyId") is null && !DocumentChildren.Contains(entityType));
    }
}
