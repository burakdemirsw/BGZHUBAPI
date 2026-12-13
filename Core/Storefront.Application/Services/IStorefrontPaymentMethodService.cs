using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Storefront.Domain.Entities;

namespace Storefront.Application.Services;

/// <summary>
/// Widget'ta sunulan ödeme yöntemleri: aktif ortak yöntemler (StorefrontPaymentMethods), eklenti için kapatılanlar
/// (StorefrontPaymentMethodMappings.IsEnabled = 0) çıkarılır. Dış sistem kodu eşlemede yoksa platformun varsayılanı alınır.
/// Kartla ödeme, mağaza açmadıkça ve PayTR hesabını kaydetmedikçe sunulmaz; hesap deneme modundaysa yalnız panelin kendi
/// deneme sohbetinde sunulur (para çekilmeden gerçek sipariş verilemesin).
/// </summary>
public interface IStorefrontPaymentMethodService
{
    /// <summary>Sohbette seçilebilecek yöntemler. <paramref name="currencyCode"/> verilirse o para birimini kabul etmeyen yöntem çıkarılır.</summary>
    Task<IReadOnlyList<StorefrontPaymentMethodOption>> GetAvailableAsync(
        StorefrontWidget widget, StorefrontChatSession session, string? currencyCode = null, CancellationToken cancellationToken = default);

    /// <summary>Yöntemin dış sistemdeki karşılığı; kapatılmış olsa da döner (ödemesi alınmış siparişin gönderimi). Platform tanımıyorsa null.</summary>
    Task<StorefrontPaymentMethodOption?> GetOptionAsync(StorefrontWidget widget, string code, CancellationToken cancellationToken = default);
}

/// <summary>Sunulabilir ödeme yöntemi ve dış sistemdeki karşılığı.</summary>
public sealed record StorefrontPaymentMethodOption(
    string Code,
    string Name,
    bool IsCashOnDelivery,
    int ExternalPaymentType,
    int? ExternalPaymentOptionId,
    int? ExternalBankAccountId);
