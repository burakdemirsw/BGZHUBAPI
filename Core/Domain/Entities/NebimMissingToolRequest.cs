using System;
using Domain.Entities.Common;

namespace Domain.Entities;

/// <summary>
/// Kullanıcı mesajında uygun Nebim tool bulunamadığında açılan kayıt.
/// </summary>
public class NebimMissingToolRequest : BaseEntity
{
    public Guid CompanyId { get; set; }
    public Guid ConversationId { get; set; }
    public Guid UserMessageId { get; set; }
    public Guid? UserId { get; set; }
    public Guid? AssistantId { get; set; }
    public string RequestText { get; set; } = string.Empty;
    public string? MatchedCategoryNamesJson { get; set; }
    public string? CandidateToolNamesJson { get; set; }
    public string ReasonCode { get; set; } = string.Empty;
    public bool IsResolved { get; set; }
}