using System.Threading;
using System.Threading.Tasks;
using Storefront.Application.DTOs.Chat;
using Storefront.Domain.Entities;

namespace Storefront.Application.Services;

/// <summary>Sohbetteki siparişin kartla ödeme formu (mağazanın PayTR hesabı).</summary>
public interface IStorefrontCardPaymentService
{
    /// <summary>Formu açmadan önce bilinen eksikleri bildirir (e-posta PayTR'de zorunludur); sorun varsa hata fırlatır.</summary>
    void EnsureReady(StorefrontPaymentCustomer customer);

    /// <summary>
    /// Siparişin ödeme formunu açar. Aynı özetin süresi dolmamış formu varsa yenisi açılmaz (müşteri iki kez ödemesin).
    /// PayTR formu açmazsa hata fırlatır.
    /// </summary>
    Task<StorefrontCardPaymentCard> StartAsync(StorefrontOrder order, StorefrontPaymentCustomer customer, CancellationToken cancellationToken = default);
}

/// <summary>PayTR'nin istediği müşteri bilgisi.</summary>
public sealed record StorefrontPaymentCustomer(string FullName, string MobilePhone, string? Email, string Address, string? Ip);
