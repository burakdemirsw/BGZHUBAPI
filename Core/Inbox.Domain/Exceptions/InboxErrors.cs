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
}
