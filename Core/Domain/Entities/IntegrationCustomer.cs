using System;
using Domain.Entities.Common;

namespace Domain.Entities;

/// <summary>
/// Entegrasyon kullanıcısı ile müşteri arasındaki ilişkiyi temsil eder.
/// </summary>
public class IntegrationCustomer : BaseEntity
{
    public Guid CompanyId { get; set; }
    public Guid IntegrationUserId { get; set; }
    public Guid CustomerId { get; set; }
    public string CreatedUserId { get; set; } = string.Empty;
    public string CreatedAddressId { get; set; } = string.Empty;

    // Navigation Properties
    public virtual Company Company { get; set; } = null!;
    public virtual IntegrationUser IntegrationUser { get; set; } = null!;
    public virtual Customer Customer { get; set; } = null!;
}
