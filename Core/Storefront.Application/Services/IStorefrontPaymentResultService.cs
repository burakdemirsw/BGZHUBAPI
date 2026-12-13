using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Billing;
using Storefront.Application.DTOs.Payment;

namespace Storefront.Application.Services;

/// <summary>
/// Sohbetteki kartlı ödemenin sonucu. Ödeme yalnız PayTR'nin imzalı bildirimiyle ya da sunucudan yapılan durum sorgusuyla
/// "ödendi" olur; tarayıcıdan gelen bilgiye bakılmaz. Sonuç sohbete asistan mesajı olarak yazılır.
/// </summary>
public interface IStorefrontPaymentResultService
{
    /// <summary>
    /// PayTR bildirimini işler. false: ödeme bu sistemin değil ya da imza tutmuyor ("OK" denmemeli). İşlenemeyen bildirimde
    /// hata fırlatır; PayTR yeniden gönderir.
    /// </summary>
    Task<bool> HandleCallbackAsync(PayTrCallback callback);

    /// <summary>Ödeme formundan dönen ziyaretçi: bildirim henüz gelmediyse ödeme PayTR'ye sorulur. Ödeme yoksa null.</summary>
    Task<StorefrontPaymentReturn?> GetReturnAsync(Guid paymentId);

    /// <summary>Bir süredir sonucu gelmeyen ödemeler (en eskisi önce). Kartla ödeme kullanılmıyorsa boş.</summary>
    Task<IReadOnlyList<Guid>> GetUnresolvedAsync(CancellationToken cancellationToken = default);

    /// <summary>Sonucu gelmeyen ödemeyi PayTR'ye sorar; süresi geçtiyse "ödenmedi" yapar.</summary>
    Task ResolveAsync(Guid paymentId);
}
