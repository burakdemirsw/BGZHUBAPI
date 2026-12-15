using System.Net;
using Domain.Exceptions;

namespace SmartAlerts.Domain.Exceptions;

/// <summary>
/// Akıllı Uyarılar uygulamasının hata kataloğu. Ana sistemin AppErrors'ı değiştirilmez; aynı <see cref="AppException"/>
/// tipini kullandığı için ExceptionHandlingMiddleware bunları da standart ApiResponse'a çevirir.
/// </summary>
public static class SmartAlertErrors
{
    public static AppException CompanyNotResolved => new("SMARTALERT_001", "Kullanıcının şirketi bulunamadı.", (int)HttpStatusCode.Forbidden);
    public static AppException SourceInvalid => new("SMARTALERT_002", "Seçilen satış kanalı şirkette açık değil ya da desteklenmiyor.", (int)HttpStatusCode.BadRequest);
    public static AppException SourceRequired => new("SMARTALERT_003", "Uygulamayı açmak için en az bir satış kanalı seçin.", (int)HttpStatusCode.BadRequest);
    public static AppException RuleNotFound(string code) => new("SMARTALERT_004", $"Bilinmeyen uyarı: {code}", (int)HttpStatusCode.BadRequest);
    public static AppException ParameterNotFound(string key) => new("SMARTALERT_005", $"Bilinmeyen uyarı sınırı: {key}", (int)HttpStatusCode.BadRequest);
    public static AppException ParameterOutOfRange(string label, int min, int max) => new("SMARTALERT_006", $"\"{label}\" {min} ile {max} arasında olmalıdır.", (int)HttpStatusCode.BadRequest);
    public static AppException AlertNotFound => new("SMARTALERT_007", "Uyarı bulunamadı.", (int)HttpStatusCode.NotFound);
    public static AppException AlertNotOpen => new("SMARTALERT_008", "Bu uyarı zaten kapanmış.", (int)HttpStatusCode.Conflict);
    public static AppException AppDisabled => new("SMARTALERT_009", "Kontrol başlatmak için önce uygulamayı açın.", (int)HttpStatusCode.BadRequest);
    public static AppException ProductSelectionNotSupported(string ruleName) => new("SMARTALERT_010", $"\"{ruleName}\" uyarısında ürün seçilmez.", (int)HttpStatusCode.BadRequest);
    public static AppException ProductRequired(string ruleName) => new("SMARTALERT_011", $"\"{ruleName}\" uyarısı için en az bir ürün seçin.", (int)HttpStatusCode.BadRequest);
    public static AppException TooManyProducts(string ruleName, int max) => new("SMARTALERT_012", $"\"{ruleName}\" uyarısı için en fazla {max} ürün seçilebilir.", (int)HttpStatusCode.BadRequest);
    public static AppException ProductNotFound => new("SMARTALERT_013", "Seçilen ürünlerden biri artık yok; sayfayı yenileyip yeniden seçin.", (int)HttpStatusCode.BadRequest);
    public static AppException CustomerListNotSupported(string ruleName) => new("SMARTALERT_014", $"\"{ruleName}\" uyarısında kara liste kullanılmaz.", (int)HttpStatusCode.BadRequest);
    public static AppException TooManyCustomers(int max) => new("SMARTALERT_015", $"Kara listeye en fazla {max} müşteri eklenebilir.", (int)HttpStatusCode.BadRequest);
    public static AppException CustomerNameRequired => new("SMARTALERT_016", "Kara listedeki her müşterinin adını yazın.", (int)HttpStatusCode.BadRequest);
    public static AppException CustomerContactRequired(string name) => new("SMARTALERT_017", $"Kara listedeki \"{name}\" için telefon ya da e-posta yazın.", (int)HttpStatusCode.BadRequest);
    public static AppException CustomerPhoneInvalid(string name) => new("SMARTALERT_018", $"Kara listedeki \"{name}\" için telefon en az 10 haneli olmalıdır.", (int)HttpStatusCode.BadRequest);
    public static AppException CustomerEmailInvalid(string name) => new("SMARTALERT_019", $"Kara listedeki \"{name}\" için e-posta geçersiz.", (int)HttpStatusCode.BadRequest);
}
