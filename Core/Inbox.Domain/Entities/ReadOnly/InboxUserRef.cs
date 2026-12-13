using System;

namespace Inbox.Domain.Entities.ReadOnly;

/// <summary>dbo.Users — kullanıcının şirketi ve temsilcinin adı için okunur.</summary>
public class InboxUserRef
{
    public Guid Id { get; set; }
    public Guid? CompanyId { get; set; }
    public string? Name { get; set; }
    public string? LastName { get; set; }
    /// <summary>Engelli kullanıcıya konuşma atanamaz.</summary>
    public bool IsBlocked { get; set; }
}
