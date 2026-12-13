using System;
using Domain.Entities.Common;

namespace Storefront.Domain.Entities;

/// <summary>
/// dbo.StorefrontSmsMessages — asistanın gönderdiği her SMS'in kaydı (SMS Raporu ekranı). Kayıt gönderim denemesinden sonra
/// yazılır ve değişmez; yeniden denenen SMS yeni satırdır.
/// </summary>
public class StorefrontSmsMessage : BaseEntity
{
    public Guid CompanyId { get; set; }
    /// <summary>SMS'in doğduğu sohbet.</summary>
    public Guid SessionId { get; set; }
    /// <summary>StorefrontCodes.SmsTypes</summary>
    public string SmsType { get; set; } = string.Empty;
    /// <summary>5XXXXXXXXX</summary>
    public string Phone { get; set; } = string.Empty;
    /// <summary>Giden metin; doğrulama kodunun kendisi yazılmaz. Kayıt tutulmaya başlamadan önceki SMS'lerde boştur.</summary>
    public string? Message { get; set; }
    /// <summary>SMS'i gönderen sağlayıcı (telsam, netgsm); sağlayıcı bulunamadıysa boş.</summary>
    public string? ProviderCode { get; set; }
    /// <summary>Sağlayıcı SMS'i kabul etti.</summary>
    public bool IsSent { get; set; }
    public string? ProviderMessageId { get; set; }
    public string? ErrorMessage { get; set; }
}
