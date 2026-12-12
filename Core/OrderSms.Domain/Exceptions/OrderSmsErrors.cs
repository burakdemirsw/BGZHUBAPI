using System.Net;
using Domain.Exceptions;

namespace OrderSms.Domain.Exceptions;

/// <summary>
/// E-Ticaret SMS uygulaması hata kataloğu. Ana sistemin AppErrors'ı değiştirilmez; aynı <see cref="AppException"/> tipini
/// kullandığı için ExceptionHandlingMiddleware bunları da standart ApiResponse'a çevirir.
/// </summary>
public static class OrderSmsErrors
{
    public static AppException CompanyNotResolved => new("ORDERSMS_001", "Kullanıcının şirketi bulunamadı.", (int)HttpStatusCode.Forbidden);
    public static AppException SourceExtensionInvalid => new("ORDERSMS_002", "Seçilen e-ticaret sitesi şirkette açık değil ya da desteklenmiyor (şimdilik yalnız Ticimax).", (int)HttpStatusCode.BadRequest);
    public static AppException SmsExtensionInvalid => new("ORDERSMS_003", "Seçilen SMS terminali şirkette açık değil.", (int)HttpStatusCode.BadRequest);
    public static AppException SettingsIncomplete => new("ORDERSMS_004", "Uygulamayı açmak için e-ticaret sitesi ve SMS terminali seçilmelidir.", (int)HttpStatusCode.BadRequest);
    public static AppException SettingsNotFound => new("ORDERSMS_005", "E-Ticaret SMS ayarları henüz kaydedilmedi.", (int)HttpStatusCode.NotFound);
    public static AppException StatusNotFound(string code) => new("ORDERSMS_006", $"Bu e-ticaret sitesinde bilinmeyen sipariş durumu: {code}", (int)HttpStatusCode.BadRequest);
    public static AppException TemplateRequired => new("ORDERSMS_007", "SMS metni boş olamaz.", (int)HttpStatusCode.BadRequest);
    public static AppException TemplateTooLong(int maxLength) => new("ORDERSMS_008", $"SMS metni en fazla {maxLength} karakter olabilir.", (int)HttpStatusCode.BadRequest);
    public static AppException CargoMappingNotFound => new("ORDERSMS_009", "Kargo eşlemesi bulunamadı.", (int)HttpStatusCode.NotFound);
    public static AppException CargoExtensionInvalid => new("ORDERSMS_010", "Seçilen kargo firması uygulamada tanımlı değil.", (int)HttpStatusCode.BadRequest);
    public static AppException CargoCodeRequired => new("ORDERSMS_011", "Sitedeki kargo kodu ve adı boş olamaz.", (int)HttpStatusCode.BadRequest);
    public static AppException CargoCodeDuplicate(string code) => new("ORDERSMS_012", $"'{code}' kodlu kargo firması zaten eşleme listesinde.", (int)HttpStatusCode.Conflict);
    public static AppException TrackingUrlInvalid => new("ORDERSMS_013", "Takip linki http:// ya da https:// ile başlamalı ve {TrackingNumber} içermelidir.", (int)HttpStatusCode.BadRequest);
    public static AppException MessageNotFound => new("ORDERSMS_014", "SMS kaydı bulunamadı.", (int)HttpStatusCode.NotFound);
    public static AppException MessageAlreadySent => new("ORDERSMS_015", "Bu SMS zaten gönderildi; tekrar gönderilmez.", (int)HttpStatusCode.Conflict);
    public static AppException PhoneInvalid => new("ORDERSMS_016", "Geçerli bir cep telefonu numarası girin (ör. 0532 123 45 67).", (int)HttpStatusCode.BadRequest);
    public static AppException OrderNotFound(string orderNumber) => new("ORDERSMS_017", $"{orderNumber} numaralı sipariş e-ticaret sitesinde bulunamadı.", (int)HttpStatusCode.NotFound);
    public static AppException SourceNotSupported(string code) => new("ORDERSMS_018", $"Bu e-ticaret sitesinden sipariş okunamıyor: {code}", (int)HttpStatusCode.BadRequest);
    public static AppException AppDisabled => new("ORDERSMS_019", "Uygulama kapalıyken yalnız sipariş numarasıyla tarama yapılabilir.", (int)HttpStatusCode.BadRequest);
    public static AppException MessageNotRetryable => new("ORDERSMS_020", "Bu kayıt yeniden gönderilemez (metni ya da telefonu yok veya takip numarası bekleniyor).", (int)HttpStatusCode.BadRequest);
    public static AppException TargetUnavailable => new("ORDERSMS_021", "E-ticaret sitesi ve SMS terminali seçili ve şirkette açık olmalıdır.", (int)HttpStatusCode.BadRequest);
    public static AppException SourceNotSelected => new("ORDERSMS_022", "Önce siparişlerin okunacağı e-ticaret sitesini seçin.", (int)HttpStatusCode.BadRequest);
    public static AppException LookbackInvalid(int min, int max) => new("ORDERSMS_024", $"Geriye bakma süresi {min} ile {max} saat arasında olmalıdır.", (int)HttpStatusCode.BadRequest);
    public static AppException WebhookUnauthorized => new("ORDERSMS_025", "Bildirimin kullanıcı adı ya da şifresi hatalı.", (int)HttpStatusCode.Unauthorized);
    public static AppException WebhookPayloadInvalid => new("ORDERSMS_026", "Bildirimde sipariş numarası ya da sipariş durumu yok; Ticimax'te işlem olarak \"Sipariş Durumu Değiştirildi\" seçilmelidir.", (int)HttpStatusCode.BadRequest);
    public static AppException ReportRangeInvalid(int maxDays) => new("ORDERSMS_023", $"Rapor aralığı en fazla {maxDays} gün olabilir ve başlangıç bitişten sonra olamaz.", (int)HttpStatusCode.BadRequest);
}
