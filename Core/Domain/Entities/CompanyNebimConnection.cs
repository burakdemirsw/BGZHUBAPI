using System;
using Domain.Entities.Common;

namespace Domain.Entities;

/// <summary>
/// Şirket bazlı Nebim ERP bağlantı bilgisi. Multi-tenant AI chatbot için ToolCall'lar bu tabloyu resolver ile okur.
/// </summary>
public class CompanyNebimConnection : BaseEntity
{
    public Guid CompanyId { get; set; }

    /// <summary>
    /// Nebim SQL Server connection string. Production için AES ile şifrelenmesi önerilir.
    /// </summary>
    public string ConnectionString { get; set; } = string.Empty;

    public bool IsActive { get; set; } = true;

    public string? Description { get; set; }

    public virtual Company? Company { get; set; }
}
