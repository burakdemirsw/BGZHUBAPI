using System;
using System.Collections.Generic;
using Domain.Entities.Common;

namespace Inbox.Domain.Entities;

/// <summary>
/// dbo.InboxConversations — kanaldan bağımsız konuşma: pazaryerinde soru, sitede sohbet oturumu. Kaynağı olan konuşmanın
/// <see cref="BaseEntity.Id"/>'si kaynak kaydın kimliğidir (MarketplaceQuestions.Id, StorefrontChatSessions.Id); böylece
/// aynı kayıt iki kez aktarılamaz. Kanala özel bilgiler (sepet, sipariş, AI taslağı) kaynak tabloda kalır.
/// </summary>
public class InboxConversation : BaseEntity
{
    public Guid CompanyId { get; set; }
    public Guid ChannelId { get; set; }
    public Guid? ContactId { get; set; }
    public byte TypeCode { get; set; }
    public byte StatusCode { get; set; }
    /// <summary>Konuşmanın kanaldaki numarası (pazaryeri soru numarası); aramada kullanılır.</summary>
    public string? ExternalThreadId { get; set; }

    /// <summary>Kanalın verdiği son cevap tarihi; geçince cevap yazılamaz. Kanal bildirmiyorsa null.</summary>
    public DateTime? ReplyDeadline { get; set; }
    /// <summary>Cevap bekleyen konuşma bu tarihten sonra "Acil" sayılır; cevap süresi hedefi olmayan kanalda null.</summary>
    public DateTime? UrgentDate { get; set; }

    /// <summary>Listede görünen ad ve telefon (kişi kaydı olmasa da dolu olabilir).</summary>
    public string? ContactName { get; set; }
    public string? ContactPhone { get; set; }
    /// <summary>Konuşmanın konusu: sorunun sorulduğu ürün.</summary>
    public string? SubjectTitle { get; set; }
    public string? SubjectImageUrl { get; set; }
    public string? SubjectUrl { get; set; }

    public DateTime? LastMessageDate { get; set; }
    public string? LastMessagePreview { get; set; }
    public byte? LastMessageRoleCode { get; set; }
    public DateTime? FirstResponseDate { get; set; }
    /// <summary>Müşteri bu tarihe kadarki cevapları gördü; kanal bildirmiyorsa null.</summary>
    public DateTime? ContactReadDate { get; set; }

    // Panel durumu: kaynağın kendi alanı varsa (site sohbeti) oradan gelir, yoksa (pazaryeri sorusu) burada tutulur.
    public int UnreadCount { get; set; }
    public bool IsMarkedUnread { get; set; }
    public Guid? AssignedUserId { get; set; }
    public bool IsAiPaused { get; set; }
    public bool IsArchived { get; set; }
    /// <summary>Yönetici gizledi: yalnız "Gizlenenler" görünümündedir; kişi yeniden yazınca listeye döner.</summary>
    public bool IsHidden { get; set; }
    public bool IsPinned { get; set; }
    public bool IsMuted { get; set; }
    public bool IsBlocked { get; set; }

    public virtual InboxChannel? Channel { get; set; }
    public virtual InboxContact? Contact { get; set; }
    public virtual ICollection<InboxMessage> Messages { get; set; } = [];
}
