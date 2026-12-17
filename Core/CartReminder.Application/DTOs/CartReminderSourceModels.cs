using System;
using System.Collections.Generic;

namespace CartReminder.Application.DTOs;

/// <summary>Siparişin ödeme durumu, hatırlatma açısından.</summary>
public enum CartReminderPaymentState
{
    /// <summary>Ödemesi bulunmuyor; hatırlatma gider.</summary>
    Unpaid,

    /// <summary>Ödendi ya da mağaza siparişi işleme aldı.</summary>
    Paid,

    /// <summary>Havale, kapıda ödeme gibi sonradan ödenecek bir yöntemle verildi.</summary>
    OfflinePayment,

    /// <summary>İptal edildi, silindi ya da pazaryeri siparişi.</summary>
    Closed
}

/// <summary>
/// E-ticaret sitesinden okunan sipariş; siteden bağımsız ortak model. ikas ve Shopify'da sipariş ödeme tamamlanınca açılır; orada
/// kayıt müşterinin yarım bıraktığı ödemedir (checkout).
/// </summary>
/// <param name="OrderNumber">
/// Kaydın sitedeki anahtarı: Ticimax'te sipariş numarası, ikas ve Shopify'da ödemenin kimliği. Hatırlatma kaydı bununla tekildir;
/// ekranda ve SMS'te gösterilmez (<paramref name="DisplayNumber"/>).
/// </param>
/// <param name="CustomerCode">Sitedeki üye kodu; üyesiz siparişte null.</param>
/// <param name="PaymentUrl">Siparişin ödeme sayfası; site vermiyorsa null.</param>
/// <param name="DisplayNumber">Mağaza panelinde görünen numara (Ticimax sipariş no, Shopify "#123…"); ikas'ta yok.</param>
/// <param name="CustomerEmail">Müşterinin e-postası; üyesiz ödemede sonraki siparişi aramak için.</param>
public sealed record CartReminderSourceOrder(
    string OrderNumber,
    DateTime OrderDateUtc,
    string? StatusName,
    CartReminderPaymentState PaymentState,
    string? CustomerCode,
    string? CustomerName,
    string? PhoneNumber,
    decimal? OrderAmount,
    string? CurrencyCode,
    string? PaymentUrl,
    string? DisplayNumber = null,
    string? CustomerEmail = null);

/// <summary>Sitenin uygulamada neleri desteklediği; panel bunlara göre alan gösterir.</summary>
/// <param name="HasOrderNumber">Müşterinin bildiği bir sipariş numarası var; yoksa SMS'teki {OrderNumber} boş kalır.</param>
/// <param name="CanSendByNumber">Panelden numarayla hatırlatma gönderilebilir.</param>
/// <param name="SupportsVoucher">Sitede hediye çeki açılabilir.</param>
/// <param name="VoucherOptions">Çekin sitede karşılığı olan seçenekleri (CartReminderCodes.VoucherOptions).</param>
/// <param name="CategoryLabel">Çekin sınırlandığı ürün grubunun sitedeki adı ("Kategori", "Koleksiyon").</param>
/// <param name="VoucherNote">Çekin mağaza panelinde nasıl göründüğü; çek açılamayan sitede null.</param>
public sealed record CartReminderSiteFeatures(
    bool HasOrderNumber,
    bool CanSendByNumber,
    bool SupportsVoucher,
    IReadOnlyCollection<string> VoucherOptions,
    string CategoryLabel,
    string? VoucherNote);
