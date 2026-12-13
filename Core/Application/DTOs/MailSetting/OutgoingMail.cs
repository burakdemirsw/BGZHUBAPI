#nullable enable

namespace Application.DTOs.MailSetting
{
    /// <summary>Uygulamanın kendi gönderdiği mail (ör. rapor). Gönderen hesap varsayılan mail ayarıdır.</summary>
    /// <param name="SenderName">Alıcının gördüğü gönderen adı; boşsa yalnız adres görünür.</param>
    /// <param name="ReplyTo">"Yanıtla" denince yazılacak adres; boşsa gönderen hesap.</param>
    /// <param name="UnsubscribeUrl">Duyuru / tanıtım mailinde listeden çıkma adresi; mail programları bunu düğme olarak gösterir.</param>
    public sealed record OutgoingMail(
        string To,
        string Subject,
        string HtmlBody,
        string? SenderName = null,
        string? ReplyTo = null,
        OutgoingMailAttachment? Attachment = null,
        string? UnsubscribeUrl = null);

    public sealed record OutgoingMailAttachment(string FileName, string ContentType, byte[] Content);
}
