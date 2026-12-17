using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using CartReminder.Application.DTOs;

namespace CartReminder.Application.Services;

/// <summary>
/// Ödemesiz siparişlerin okunduğu e-ticaret sitesi. Yeni site (ikas, Shopify) eklemek: bu arayüzü yazıp
/// CartReminderServiceRegistration'a tek satır kayıt eklemek yeterlidir; uygulama siteyi kendiliğinden seçtirir. Okuma hatası
/// yutulmaz: "ödemesiz sipariş yok" ile "site okunamadı" ayırt edilebilmelidir.
/// </summary>
public interface ICartReminderOrderSource
{
    /// <summary>Eklentinin kodu (dbo.ExtensionDefinitions.Code, küçük harf).</summary>
    string ProviderCode { get; }

    /// <summary>Verilen aralıkta (UTC) verilmiş ve ödemesi bulunmayan siparişler, en yenisi önce.</summary>
    Task<IReadOnlyList<CartReminderSourceOrder>> GetUnpaidOrdersAsync(Guid companyId, DateTime startUtc, DateTime endUtc, CancellationToken cancellationToken = default);

    /// <summary>Siparişin güncel hâli; sitede yoksa null.</summary>
    Task<CartReminderSourceOrder?> GetOrderAsync(Guid companyId, string orderNumber, CancellationToken cancellationToken = default);

    /// <summary>Müşteri bu siparişten sonra başka bir sipariş verip tamamlamış mı (ödenmiş ya da sonradan ödenecek).</summary>
    Task<bool> HasLaterOrderAsync(Guid companyId, CartReminderSourceOrder order, CancellationToken cancellationToken = default);

    /// <summary>Müşterinin sitede SMS izni var mı; üyesi olmayan siparişte false.</summary>
    Task<bool> HasSmsPermissionAsync(Guid companyId, CartReminderSourceOrder order, CancellationToken cancellationToken = default);

    /// <summary>Sitenin adresi (https://…); bilinmiyorsa null.</summary>
    Task<string?> GetSiteUrlAsync(Guid companyId, CancellationToken cancellationToken = default);
}
