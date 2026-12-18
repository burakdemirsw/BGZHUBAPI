using System;
using Domain.Entities.Common;

namespace Storefront.Domain.Entities;

/// <summary>
/// dbo.SocialAssistantConversations — asistanın bir sosyal medya yazışmasındaki durumu. <see cref="BaseEntity.Id"/> kaynak
/// yazışmanın kimliğidir (dbo.InstagramConversations.Id). Hangi müşteri mesajına kadar cevap yazıldığı ve temsilcinin yazdığı
/// burada izlenir; "AI durduruldu" bilgisi Sohbetler'in satırındadır (temsilci panelden değiştirir).
/// </summary>
public class SocialAssistantConversation : BaseEntity
{
    public Guid CompanyId { get; set; }
    public string ChannelCode { get; set; } = string.Empty;
    /// <summary>Cevaplanan (ya da atlanan) en son müşteri mesajının zamanı (UTC); bundan sonrakiler yeni sorudur.</summary>
    public DateTime? HandledUntil { get; set; }
    /// <summary>Temsilcinin yazdığına bakılan son an (UTC): bundan sonra temsilci yazarsa AI o konuşmada durur.</summary>
    public DateTime? CheckedUntil { get; set; }
    /// <summary>Son mesaja cevap üretme denemeleri; sınır dolunca mesaj temsilciye kalır.</summary>
    public int FailedAttempts { get; set; }
    public string? LastError { get; set; }
    /// <summary>Asistanın bu konuşmaya son yazdığı an (UTC).</summary>
    public DateTime? LastReplyDate { get; set; }
    /// <summary>
    /// Mesai dışı mesajının son gönderildiği an (UTC). Cevabı temsilci verecekken (AI durdu, kredi bitti) mesai dışında yazan
    /// müşteriye bir kapalı sürede bir kez gider.
    /// </summary>
    public DateTime? OutOfHoursNoticeDate { get; set; }
}
