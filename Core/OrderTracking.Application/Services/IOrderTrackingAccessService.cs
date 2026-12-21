using System;
using OrderTracking.Application.DTOs;

namespace OrderTracking.Application.Services
{
    /// <summary>
    /// Müşteriye açık sipariş takip ekranının erişim anahtarı: sipariş SMS kodu ya da telefonla doğrulanınca verilir, siparişin
    /// bilgisini döndüren ya da siparişe iş yapan uçlar onu ister. Anahtar tek siparişe (şirket + site + sipariş numarası)
    /// bağlıdır ve süresi kısadır; sunucu belleğinde tutulur (API yeniden başlayınca müşteri yeniden doğrular).
    /// </summary>
    public interface IOrderTrackingAccessService
    {
        /// <summary>Doğrulanan sipariş için yeni anahtar üretir.</summary>
        OrderTrackingAccessToken Issue(Guid companyId, Guid extensionId, string orderNumber);

        /// <summary>
        /// Anahtar bu sipariş için verilmiş ve süresi dolmamış olmalı; değilse <c>AppErrors.OrderTrackingAccessRequired</c> (403)
        /// fırlatılır. Sipariş numarası büyük / küçük harf ve baştaki / sondaki boşluk gözetmeden karşılaştırılır.
        /// </summary>
        void Ensure(string? token, Guid companyId, Guid extensionId, string orderNumber);
    }
}
