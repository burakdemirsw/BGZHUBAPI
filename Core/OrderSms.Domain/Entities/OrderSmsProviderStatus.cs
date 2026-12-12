using Domain.Entities.Common;

namespace OrderSms.Domain.Entities;

/// <summary>
/// dbo.OrderSmsProviderStatuses — e-ticaret sitesinin sipariş durumları (kod tablosu, şirketten bağımsız). Şirket her
/// durum için ayrı SMS metni yazar (<see cref="OrderSmsTemplate"/>); metni açık olmayan durumda SMS gitmez.
/// Yeni site ya da durum eklemek kod değil satır eklemektir. Tekillik: (ProviderCode, StatusCode).
/// </summary>
public class OrderSmsProviderStatus : BaseEntity
{
    /// <summary>dbo.ExtensionDefinitions.Code (küçük harf), ör. ticimax.</summary>
    public string ProviderCode { get; set; } = string.Empty;

    /// <summary>Sitenin durum kodu metin olarak (Ticimax WebSiparisDurumlari sayısı).</summary>
    public string StatusCode { get; set; } = string.Empty;

    /// <summary>Panelde ve {StatusName} yer tutucusunda kullanılan Türkçe durum adı.</summary>
    public string StatusName { get; set; } = string.Empty;

    public string? Description { get; set; }

    /// <summary>Şirket kendi metnini yazmadıysa panelde önerilen metin.</summary>
    public string DefaultTemplate { get; set; } = string.Empty;

    /// <summary>
    /// Sipariş bu süreden (saat) eskiyse durumun SMS'i gönderilmez; boşsa sınır yok. Eski bir siparişin geç onaylanmasıyla
    /// "siparişiniz alındı" gitmesin diye kullanılır.
    /// </summary>
    public int? MaxOrderAgeHours { get; set; }

    public int SortOrder { get; set; }

    public bool IsActive { get; set; } = true;
}
