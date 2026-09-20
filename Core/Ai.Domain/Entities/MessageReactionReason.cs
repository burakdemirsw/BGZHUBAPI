using System;
using Domain.Entities;
using Ai.Domain.Entities;
using Domain.Entities.Common;

namespace Ai.Domain.Entities;

/// <summary>
/// Mesajlara atılan dislike veya like durumlarındaki geri bildirim gerekçelerini tutar.
/// </summary>
public class MessageReactionReason : BaseEntity
{
    public Guid MessageId { get; set; }
    public Guid UserId { get; set; }
    public bool IsLiked { get; set; }
    public string Reason { get; set; } = string.Empty;
    public string? Description { get; set; }

    // Navigation
    public virtual Message? Message { get; set; }
    public virtual User? User { get; set; }
}
