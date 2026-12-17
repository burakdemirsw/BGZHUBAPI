using System;
using Domain.Entities.Common;

namespace CartReminder.Domain.Entities;

/// <summary>
/// dbo.CartReminderMessages — ödemesi bulunmayan bir siparişin hatırlatma kaydı. Tekillik (SourceCompanyExtensionId, OrderNumber):
/// <b>bir siparişe yalnız bir SMS gider</b>. Kayıt SMS'ten önce açılır; reddedilen SMS aynı satırda yeniden denenir.
/// </summary>
public class CartReminderMessage : BaseEntity
{
    public Guid CompanyId { get; set; }

    public Guid SourceCompanyExtensionId { get; set; }

    /// <summary>Kaydın sitedeki anahtarı: Ticimax'te sipariş numarası, ikas ve Shopify'da ödemenin kimliği. Ekranda gösterilmez.</summary>
    public string OrderNumber { get; set; } = string.Empty;

    /// <summary>Mağaza panelinde görünen numara (Ticimax sipariş no, Shopify "#123…"); ikas'ta null.</summary>
    public string? DisplayNumber { get; set; }

    /// <summary>Siparişin verildiği an (UTC).</summary>
    public DateTime OrderDate { get; set; }

    public decimal? OrderAmount { get; set; }

    public string? CurrencyCode { get; set; }

    /// <summary>Sitedeki üye kodu; üyesiz siparişte null.</summary>
    public string? CustomerCode { get; set; }

    public string? CustomerName { get; set; }

    /// <summary>Gönderilen numara (ülke kodsuz 10 hane).</summary>
    public string? PhoneNumber { get; set; }

    /// <summary>Yer tutucuları doldurulmuş metin; gönderilirken yazılır.</summary>
    public string? Message { get; set; }

    /// <summary>Kullanılan SMS terminalinin kodu (telsam, netgsm).</summary>
    public string? SmsProviderCode { get; set; }

    /// <summary><see cref="Constants.CartReminderCodes.MessageStatuses"/></summary>
    public byte StatusCode { get; set; }

    /// <summary><see cref="Constants.CartReminderCodes.Reasons"/> ya da SMS firmasının hata kodu.</summary>
    public string? ReasonCode { get; set; }

    public string? ReasonMessage { get; set; }

    /// <summary>Panelden sipariş numarasıyla açıldı.</summary>
    public bool IsManual { get; set; }

    /// <summary>Bekleyen SMS'in gönderileceği an (UTC).</summary>
    public DateTime SendAfterDate { get; set; }

    public int TryCount { get; set; }

    public DateTime? LastTryDate { get; set; }

    public DateTime? SentDate { get; set; }

    public string? ProviderMessageId { get; set; }

    /// <summary>Sitede açılan ve doğrulanan hediye çeki; çek verilmediyse null. Yeniden denemede aynı çek kullanılır.</summary>
    public string? VoucherCode { get; set; }

    /// <summary><see cref="Constants.CartReminderCodes.DiscountTypes"/></summary>
    public string? VoucherDiscountType { get; set; }

    public decimal? VoucherDiscountValue { get; set; }

    public decimal? VoucherMinimumAmount { get; set; }

    /// <summary>Çekin geçtiği son gün (Türkiye günü).</summary>
    public DateOnly? VoucherEndDate { get; set; }

    /// <summary>Çek açılamadıysa nedeni; SMS çeksiz metinle gider.</summary>
    public string? VoucherError { get; set; }
}
