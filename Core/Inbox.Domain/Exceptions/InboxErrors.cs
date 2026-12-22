using System.Net;
using Domain.Exceptions;

namespace Inbox.Domain.Exceptions;

/// <summary>
/// Mesaj Merkezi hata kataloğu. Aynı <see cref="AppException"/> tipini kullandığı için ExceptionHandlingMiddleware bunları
/// da standart ApiResponse'a çevirir. Kanalın kendi hataları (STOREFRONT_xxx, pazaryeri) olduğu gibi geçer.
/// </summary>
public static class InboxErrors
{
    public static AppException CompanyNotResolved => new("INBOX_001", "Kullanıcının şirketi bulunamadı.", (int)HttpStatusCode.Forbidden);
    public static AppException ConversationNotFound => new("INBOX_002", "Konuşma bulunamadı.", (int)HttpStatusCode.NotFound);
    public static AppException MessageRequired => new("INBOX_003", "Mesaj boş olamaz.", (int)HttpStatusCode.BadRequest);
    public static AppException MessageLengthInvalid(int min, int max) => new("INBOX_004",
        min > 1 ? $"Mesaj {min}-{max} karakter olmalıdır." : $"Mesaj en fazla {max} karakter olabilir.", (int)HttpStatusCode.BadRequest);
    public static AppException NotSupported(string channelName) => new("INBOX_005", $"{channelName} bu işlemi desteklemiyor.", (int)HttpStatusCode.BadRequest);
    public static AppException AssigneeInvalid => new("INBOX_006", "Seçilen kullanıcı bulunamadı ya da engelli.", (int)HttpStatusCode.BadRequest);
    public static AppException ReplyBlocked(string reason) => new("INBOX_007", reason, (int)HttpStatusCode.Conflict);
    public static AppException HideAccessDenied => new("INBOX_014", "Yazışmayı yalnız Şirket Yöneticisi gizleyebilir ya da geri getirebilir.", (int)HttpStatusCode.Forbidden);
    public static AppException BulkSelectionInvalid(int max) => new("INBOX_015", $"Toplu işlem için en az 1, en fazla {max} konuşma seçin.", (int)HttpStatusCode.BadRequest);
    public static AppException BulkActionInvalid => new("INBOX_016", "Bu toplu işlem bilinmiyor.", (int)HttpStatusCode.BadRequest);

    // Müşteri şikâyetleri
    public static AppException ComplaintNotFound => new("INBOX_008", "Şikâyet kaydı bulunamadı.", (int)HttpStatusCode.NotFound);
    public static AppException ComplaintTypeNotFound => new("INBOX_009", "Şikâyet tipi bulunamadı ya da pasif.", (int)HttpStatusCode.BadRequest);
    public static AppException ComplaintTypeNameTaken => new("INBOX_010", "Bu adla bir şikâyet tipi zaten var.", (int)HttpStatusCode.Conflict);
    public static AppException ComplaintTypeInUse => new("INBOX_011", "Bu tipte kayıtlı şikâyet var; silmek yerine pasif yapın.", (int)HttpStatusCode.Conflict);
    public static AppException ComplaintTextInvalid(string field, int max) => new("INBOX_012", $"{field} boş olamaz, en fazla {max} karakter olabilir.", (int)HttpStatusCode.BadRequest);
    public static AppException ComplaintAccessDenied => new("INBOX_013", "Sohbetler'de görebildiğiniz bir hesap yok.", (int)HttpStatusCode.Forbidden);

    // Sosyal medya raporu
    public static AppException DirectReportAccessDenied => new("INBOX_019", "Sohbetler'de görebildiğiniz bir sosyal medya hesabı yok.", (int)HttpStatusCode.Forbidden);
    public static AppException ReportRangeInvalid(int maxDays) => new("INBOX_020", $"Başlangıç tarihi bitişten sonra olamaz; rapor en fazla {maxDays} günlük olabilir.", (int)HttpStatusCode.BadRequest);
}
