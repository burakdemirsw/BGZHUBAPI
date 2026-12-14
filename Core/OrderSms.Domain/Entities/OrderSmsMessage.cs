using System;
using Domain.Entities.Common;

namespace OrderSms.Domain.Entities;

/// <summary>
/// dbo.OrderSmsMessages — bir siparişin bir durumu için SMS kaydı. Tekillik (SourceCompanyExtensionId, OrderNumber,
/// ProviderStatusCode): aynı sipariş için aynı durumun SMS'i bir kez açılır; başarısız gönderim aynı satırda
/// <see cref="TryCount"/> artırılarak tekrar denenir. Kayıt SMS'ten <b>önce</b> açılır (<c>Sending</c>), böylece sonuç
/// yazılamasa bile sipariş ikinci kez "gönderilmemiş" sayılmaz.
/// </summary>
public class OrderSmsMessage : BaseEntity
{
    public Guid CompanyId { get; set; }

    public Guid SourceCompanyExtensionId { get; set; }

    public string OrderNumber { get; set; } = string.Empty;

    /// <summary>Sitedeki sipariş kimliği (Ticimax sipariş ID); siparişi yeniden okumak için.</summary>
    public string? ExternalOrderId { get; set; }

    /// <summary>SMS'i tetikleyen sipariş durumu (dbo.OrderSmsProviderStatuses.StatusCode).</summary>
    public string ProviderStatusCode { get; set; } = string.Empty;

    /// <summary>Durumun gönderim anındaki adı; katalog sonradan değişse de iz kalır.</summary>
    public string? ProviderStatusName { get; set; }

    /// <summary>Siparişin kaynağı (<see cref="OrderSmsChannelSetting.ChannelKey"/>); eski kayıtlarda null.</summary>
    public string? ChannelKey { get; set; }

    public string? CustomerName { get; set; }

    /// <summary>Gönderilen numara (ülke kodsuz 10 hane).</summary>
    public string? PhoneNumber { get; set; }

    /// <summary>Yer tutucuları doldurulmuş metin.</summary>
    public string? Message { get; set; }

    /// <summary>Kullanılan SMS terminalinin kodu (telsam, netgsm).</summary>
    public string? SmsProviderCode { get; set; }

    /// <summary><see cref="Constants.OrderSmsCodes.MessageStatuses"/></summary>
    public byte StatusCode { get; set; }

    public int TryCount { get; set; }

    public DateTime? LastTryDate { get; set; }

    /// <summary>
    /// Sessiz saatte bekletilen SMS'in gönderileceği an (UTC). Gönderimden sonra da kalır: geriye bakma süresi bekletilen
    /// kayıtta bu andan başlar. Bekletilmeyen kayıtta null.
    /// </summary>
    public DateTime? SendAfterDate { get; set; }

    public DateTime? SentDate { get; set; }

    public string? ProviderMessageId { get; set; }

    public string? ErrorCode { get; set; }

    public string? ErrorMessage { get; set; }
}
