using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.Marketplace;

namespace Extension.Application.Services.Marketplace;

/// <summary>
/// ikas'ta yarım kalan ödemeler ve sahiplerinin durumu. Siteye ulaşılamazsa istisna fırlatır; kayıt yokmuş gibi davranılmaz.
/// </summary>
public interface IIkasCheckoutService
{
    /// <summary>Son hareketi verilen aralıkta (UTC) olan, tamamlanmamış ödemeler; en yenisi önce.</summary>
    Task<IReadOnlyList<IkasCheckout>> GetAbandonedCheckoutsAsync(Guid companyId, DateTime startUtc, DateTime endUtc, CancellationToken cancellationToken = default);

    /// <summary>Ödemenin güncel hâli, devam adresiyle birlikte; ikas artık göstermiyorsa null.</summary>
    Task<IkasCheckout?> GetCheckoutAsync(Guid companyId, string checkoutId, CancellationToken cancellationToken = default);

    /// <summary>Müşteri (kimliği yoksa e-postası) bu andan sonra geçerli bir sipariş vermiş mi.</summary>
    Task<bool> HasOrderAfterAsync(Guid companyId, string? customerId, string? email, DateTime afterUtc, CancellationToken cancellationToken = default);

    /// <summary>Müşteri mağazada SMS almayı kabul etmiş mi.</summary>
    Task<bool> HasSmsConsentAsync(Guid companyId, string customerId, CancellationToken cancellationToken = default);

    /// <summary>Mağazanın adresi (https://…). Varsayılan alan adı okunamazsa <c>{mağaza}.myikas.com</c> adresidir.</summary>
    Task<string?> GetStoreUrlAsync(Guid companyId, CancellationToken cancellationToken = default);
}
