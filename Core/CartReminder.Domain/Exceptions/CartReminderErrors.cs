using System.Net;
using Domain.Exceptions;

namespace CartReminder.Domain.Exceptions;

/// <summary>
/// Sepet Hatırlatma uygulaması hata kataloğu. Ana sistemin AppErrors'ı değiştirilmez; aynı <see cref="AppException"/> tipini
/// kullandığı için ExceptionHandlingMiddleware bunları da standart ApiResponse'a çevirir.
/// </summary>
public static class CartReminderErrors
{
    public static AppException CompanyNotResolved => new("CARTREMINDER_001", "Kullanıcının şirketi bulunamadı.", (int)HttpStatusCode.Forbidden);
    public static AppException SourceExtensionInvalid => new("CARTREMINDER_002", "Seçilen e-ticaret sitesi şirkette açık değil ya da desteklenmiyor (Ticimax, ikas, Shopify).", (int)HttpStatusCode.BadRequest);
    public static AppException SmsExtensionInvalid => new("CARTREMINDER_003", "Seçilen SMS terminali şirkette açık değil.", (int)HttpStatusCode.BadRequest);
    public static AppException SettingsIncomplete => new("CARTREMINDER_004", "Uygulamayı açmak için e-ticaret sitesi ve SMS terminali seçilmelidir.", (int)HttpStatusCode.BadRequest);
    public static AppException DelayInvalid(int min, int max) => new("CARTREMINDER_005", $"Bekleme süresi {min} dakika ile {max / 60} saat arasında olmalıdır.", (int)HttpStatusCode.BadRequest);
    public static AppException SendHoursInvalid => new("CARTREMINDER_006", "Gönderim saatleri 09:00 gibi yazılmalı ve başlangıç bitişten önce olmalıdır.", (int)HttpStatusCode.BadRequest);
    public static AppException CooldownInvalid(int max) => new("CARTREMINDER_007", $"Aynı müşteriye tekrar SMS süresi 0 ile {max} gün arasında olmalıdır.", (int)HttpStatusCode.BadRequest);
    public static AppException AmountInvalid => new("CARTREMINDER_008", "Tutar sıfırdan küçük olamaz ve 1.000.000'u geçemez.", (int)HttpStatusCode.BadRequest);
    public static AppException TemplateRequired => new("CARTREMINDER_009", "SMS metni boş olamaz.", (int)HttpStatusCode.BadRequest);
    public static AppException TemplateTooLong(int maxLength) => new("CARTREMINDER_010", $"SMS metni en fazla {maxLength} karakter olabilir.", (int)HttpStatusCode.BadRequest);
    public static AppException VoucherCodePlaceholderMissing => new("CARTREMINDER_011", "Hediye çekli metinde çekin kodu ({VoucherCode}) bulunmalıdır.", (int)HttpStatusCode.BadRequest);
    public static AppException VoucherPlaceholderNotAllowed => new("CARTREMINDER_012", "Çeksiz metinde hediye çeki alanları kullanılamaz.", (int)HttpStatusCode.BadRequest);
    public static AppException StoreUrlInvalid => new("CARTREMINDER_013", "Mağaza bağlantısı http:// ya da https:// ile başlamalıdır.", (int)HttpStatusCode.BadRequest);
    public static AppException DiscountTypeInvalid => new("CARTREMINDER_014", "Hediye çekinin tipi tutar ya da oran olmalıdır.", (int)HttpStatusCode.BadRequest);
    public static AppException DiscountValueInvalid => new("CARTREMINDER_015", "İndirim sıfırdan büyük olmalı; oran seçiliyse 100'ü geçmemelidir.", (int)HttpStatusCode.BadRequest);
    public static AppException ValidDaysInvalid(int max) => new("CARTREMINDER_016", $"Çekin geçerlilik süresi 1 ile {max} gün arasında olmalıdır.", (int)HttpStatusCode.BadRequest);
    public static AppException UsageCountInvalid(int max) => new("CARTREMINDER_017", $"Kullanım sayısı 1 ile {max} arasında olmalıdır.", (int)HttpStatusCode.BadRequest);
    public static AppException CodePrefixInvalid(int max) => new("CARTREMINDER_018", $"Kodun başı en fazla {max} karakter olmalı; yalnız İngilizce büyük harf ve rakam kullanılır.", (int)HttpStatusCode.BadRequest);
    public static AppException VoucherPlatformRequired => new("CARTREMINDER_019", "Çekin geçeceği en az bir yer (site, mobil site, uygulama) seçilmelidir.", (int)HttpStatusCode.BadRequest);
    public static AppException VoucherScopeInvalid => new("CARTREMINDER_020", "Seçilen kategori ya da marka sitede bulunamadı.", (int)HttpStatusCode.BadRequest);
    public static AppException VoucherCustomerMissing => new("CARTREMINDER_021", "Sipariş bir üyeye ait değil; hediye çeki yalnız üyeye açılır.", (int)HttpStatusCode.Conflict);
    public static AppException PhoneInvalid => new("CARTREMINDER_022", "Geçerli bir cep telefonu numarası girin (ör. 0532 123 45 67).", (int)HttpStatusCode.BadRequest);
    public static AppException OrderNumberRequired => new("CARTREMINDER_023", "Sipariş numarası girin.", (int)HttpStatusCode.BadRequest);
    public static AppException OrderNotFound(string? orderNumber) => new("CARTREMINDER_024", orderNumber is null ? "Sipariş e-ticaret sitesinde bulunamadı." : $"{orderNumber} numaralı sipariş e-ticaret sitesinde bulunamadı.", (int)HttpStatusCode.NotFound);
    public static AppException OrderNotUnpaid(string reason) => new("CARTREMINDER_025", $"Bu siparişe hatırlatma gönderilmez: {reason}", (int)HttpStatusCode.Conflict);
    public static AppException MessageNotFound => new("CARTREMINDER_026", "Hatırlatma kaydı bulunamadı.", (int)HttpStatusCode.NotFound);
    public static AppException MessageAlreadySent => new("CARTREMINDER_027", "Bu siparişe hatırlatma SMS'i zaten gitti; bir siparişe yalnız bir SMS gönderilir.", (int)HttpStatusCode.Conflict);
    public static AppException MessageNotSendable => new("CARTREMINDER_028", "Bu kayıt gönderilemez.", (int)HttpStatusCode.Conflict);
    public static AppException TargetUnavailable => new("CARTREMINDER_029", "E-ticaret sitesi ve SMS terminali seçili ve şirkette açık olmalıdır.", (int)HttpStatusCode.BadRequest);
    public static AppException SourceNotSelected => new("CARTREMINDER_030", "Önce siparişlerin okunacağı e-ticaret sitesini seçin.", (int)HttpStatusCode.BadRequest);
    public static AppException VoucherNotSupported => new("CARTREMINDER_031", "Seçili e-ticaret sitesinde hediye çeki açma henüz desteklenmiyor.", (int)HttpStatusCode.BadRequest);
    public static AppException VoucherRejected(string detail) => new("CARTREMINDER_033", $"Hediye çeki sitede açılamadı: {detail}", (int)HttpStatusCode.BadGateway);
    public static AppException SendInProgress => new("CARTREMINDER_032", "Bu hatırlatma gönderiliyor ya da gönderimi yarıda kaldı; bir siparişe ikinci SMS gönderilmez.", (int)HttpStatusCode.Conflict);
}
