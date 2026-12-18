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
    public static AppException SourceInvalid => new("SMARTALERT_002", "Seçilen site şirkette açık değil ya da desteklenmiyor.", (int)HttpStatusCode.BadRequest);
    public static AppException SourceRequired => new("SMARTALERT_003", "Uygulamayı açmak için en az bir site seçin.", (int)HttpStatusCode.BadRequest);
    public static AppException TriggerNotFound(string code) => new("SMARTALERT_004", $"Bilinmeyen olay: {code}", (int)HttpStatusCode.BadRequest);
    public static AppException ParameterNotFound(string key) => new("SMARTALERT_005", $"Bilinmeyen sınır: {key}", (int)HttpStatusCode.BadRequest);
    public static AppException ParameterOutOfRange(string label, int min, int max) => new("SMARTALERT_006", $"\"{label}\" {min} ile {max} arasında olmalıdır.", (int)HttpStatusCode.BadRequest);
    public static AppException AlertNotFound => new("SMARTALERT_007", "Uyarı bulunamadı.", (int)HttpStatusCode.NotFound);
    public static AppException AlertNotOpen => new("SMARTALERT_008", "Bu uyarı zaten kapanmış.", (int)HttpStatusCode.Conflict);
    public static AppException NoSourceSelected => new("SMARTALERT_009", "Ürün listesini okumak için önce izlenecek siteyi seçin.", (int)HttpStatusCode.BadRequest);
    public static AppException ProductSelectionNotSupported(string triggerName) => new("SMARTALERT_010", $"\"{triggerName}\" olayında ürün seçilmez.", (int)HttpStatusCode.BadRequest);
    public static AppException ProductRequired => new("SMARTALERT_011", "Bu otomasyon için en az bir ürün ya da ürün grubu seçin.", (int)HttpStatusCode.BadRequest);
    public static AppException TooManyProducts(int max) => new("SMARTALERT_012", $"Bir otomasyon için en fazla {max} ürün seçilebilir.", (int)HttpStatusCode.BadRequest);
    public static AppException ProductNotFound => new("SMARTALERT_013", "Seçilen ürünlerden biri artık yok; sayfayı yenileyip yeniden seçin.", (int)HttpStatusCode.BadRequest);
    public static AppException CustomerListNotSupported(string triggerName) => new("SMARTALERT_014", $"\"{triggerName}\" olayında müşteri listesi kullanılmaz.", (int)HttpStatusCode.BadRequest);
    public static AppException TooManyCustomers(int max) => new("SMARTALERT_015", $"Listeye en fazla {max} müşteri eklenebilir.", (int)HttpStatusCode.BadRequest);
    public static AppException CustomerNameRequired => new("SMARTALERT_016", "Listedeki her müşterinin adını yazın.", (int)HttpStatusCode.BadRequest);
    public static AppException CustomerContactRequired(string name) => new("SMARTALERT_017", $"Listedeki \"{name}\" için telefon ya da e-posta yazın.", (int)HttpStatusCode.BadRequest);
    public static AppException CustomerPhoneInvalid(string name) => new("SMARTALERT_018", $"Listedeki \"{name}\" için telefon en az 10 haneli olmalıdır.", (int)HttpStatusCode.BadRequest);
    public static AppException CustomerEmailInvalid(string name) => new("SMARTALERT_019", $"Listedeki \"{name}\" için e-posta geçersiz.", (int)HttpStatusCode.BadRequest);
    public static AppException AutomationNotFound => new("SMARTALERT_020", "Otomasyon bulunamadı; sayfayı yenileyin.", (int)HttpStatusCode.NotFound);
    public static AppException AutomationNameRequired => new("SMARTALERT_021", "Otomasyonun adını yazın.", (int)HttpStatusCode.BadRequest);
    public static AppException TooManyAutomations(int max) => new("SMARTALERT_022", $"En fazla {max} otomasyon kurulabilir.", (int)HttpStatusCode.BadRequest);
    public static AppException CustomerRequired => new("SMARTALERT_023", "Listeye en az bir müşteri ekleyin.", (int)HttpStatusCode.BadRequest);
    public static AppException ProductGroupNotFound => new("SMARTALERT_024", "Ürün grubu bulunamadı; sayfayı yenileyin.", (int)HttpStatusCode.NotFound);
    public static AppException ProductGroupNameRequired => new("SMARTALERT_025", "Grubun adını yazın.", (int)HttpStatusCode.BadRequest);
    public static AppException ProductGroupNameTaken(string name) => new("SMARTALERT_026", $"\"{name}\" adında bir ürün grubu zaten var.", (int)HttpStatusCode.Conflict);
    public static AppException TooManyProductGroups(int max) => new("SMARTALERT_027", $"En fazla {max} ürün grubu kurulabilir.", (int)HttpStatusCode.BadRequest);
    public static AppException TooManyGroupProducts(int max) => new("SMARTALERT_028", $"Bir gruba en fazla {max} ürün eklenebilir.", (int)HttpStatusCode.BadRequest);
    public static AppException ProductGroupInUse(string automationNames) => new("SMARTALERT_029", $"Bu grup şu otomasyonlarda kullanılıyor: {automationNames}. Silmeden önce otomasyonlardan çıkarın.", (int)HttpStatusCode.Conflict);
    public static AppException ProductGroupEmpty => new("SMARTALERT_030", "Gruba en az bir ürün ekleyin.", (int)HttpStatusCode.BadRequest);
    public static AppException EndDateBeforeStart => new("SMARTALERT_031", "Bitiş tarihi başlangıç tarihinden önce olamaz.", (int)HttpStatusCode.BadRequest);
    public static AppException EndDatePassed => new("SMARTALERT_032", "Bitiş tarihi geçmiş bir gün olamaz.", (int)HttpStatusCode.BadRequest);
    public static AppException ScheduleRequired => new("SMARTALERT_033", "Otomasyonun başlangıç ve bitiş tarihini seçin.", (int)HttpStatusCode.BadRequest);
    public static AppException ScheduleTooLong(int maxDays) => new("SMARTALERT_034", $"Başlangıç ile bitiş arasında en çok {maxDays} gün olabilir; bitiş tarihi başlangıçtan en geç {maxDays} gün sonra olmalıdır.", (int)HttpStatusCode.BadRequest);
    public static AppException ScheduleMissing => new("SMARTALERT_035", "Bu otomasyonun tarihi yok; açmadan önce düzenleyip başlangıç ve bitiş tarihini seçin.", (int)HttpStatusCode.BadRequest);
}
