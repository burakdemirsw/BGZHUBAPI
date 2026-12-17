using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using CartReminder.Application.DTOs;

namespace CartReminder.Application.Services;

/// <summary>
/// Ödemesiz siparişlerin okunduğu e-ticaret sitesi (Ticimax, ikas, Shopify). Yeni site eklemek: bu arayüzü yazıp
/// CartReminderServiceRegistration'a tek satır kayıt eklemek yeterlidir; uygulama siteyi kendiliğinden seçtirir. Okuma hatası
/// yutulmaz: "ödemesiz sipariş yok" ile "site okunamadı" ayırt edilebilmelidir.
/// </summary>
public interface ICartReminderOrderSource
{
    /// <summary>Eklentinin kodu (dbo.ExtensionDefinitions.Code, küçük harf).</summary>
    string ProviderCode { get; }

    /// <summary>Müşterinin bildiği bir sipariş numarası var mı (SMS'teki {OrderNumber}).</summary>
    bool HasOrderNumber { get; }

    /// <summary>Panelde numarayla (<see cref="CartReminderSourceOrder.DisplayNumber"/>) hatırlatma gönderilebilir mi.</summary>
    bool CanSendByNumber { get; }

    /// <summary>Verilen aralıkta (UTC) verilmiş ve ödemesi bulunmayan siparişler, en yenisi önce.</summary>
    Task<IReadOnlyList<CartReminderSourceOrder>> GetUnpaidOrdersAsync(Guid companyId, DateTime startUtc, DateTime endUtc, CancellationToken cancellationToken = default);

    /// <summary>Siparişin güncel hâli; anahtarıyla ya da panelde görünen numarasıyla aranır. Sitede yoksa null.</summary>
    Task<CartReminderSourceOrder?> GetOrderAsync(Guid companyId, string orderNumber, CancellationToken cancellationToken = default);

    /// <summary>Müşteri bu siparişten sonra başka bir sipariş verip tamamlamış mı (ödenmiş ya da sonradan ödenecek).</summary>
    Task<bool> HasLaterOrderAsync(Guid companyId, CartReminderSourceOrder order, CancellationToken cancellationToken = default);

    /// <summary>Müşterinin sitede SMS izni var mı; üyesi olmayan siparişte false.</summary>
    Task<bool> HasSmsPermissionAsync(Guid companyId, CartReminderSourceOrder order, CancellationToken cancellationToken = default);

    /// <summary>Sitenin adresi (https://…); bilinmiyorsa null.</summary>
    Task<string?> GetSiteUrlAsync(Guid companyId, CancellationToken cancellationToken = default);
}
