using System;

namespace Inbox.Domain.Entities.ReadOnly;

/// <summary>dbo.CompanyExtensions — hesabın platformunu bulmak için okunur.</summary>
public class InboxCompanyExtensionRef
{
    public Guid Id { get; set; }
    public Guid ExtensionId { get; set; }
}

/// <summary>dbo.ExtensionDefinitions — platformun adı ve logosu için okunur.</summary>
public class InboxExtensionRef
{
    public Guid Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? PhotoUrl { get; set; }
}
