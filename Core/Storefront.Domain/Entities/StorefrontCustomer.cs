using System;
using System.Collections.Generic;
using Domain.Entities.Common;

namespace Storefront.Domain.Entities;

/// <summary>
/// dbo.StorefrontCustomers — sohbetten açılan müşteri kartı. İletişim, adres, varsayılanlar ve dış sistem
/// karşılıkları ayrı katmanlardadır.
/// </summary>
public class StorefrontCustomer : BaseEntity
{
    public Guid CompanyId { get; set; }
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public bool IsIndividual { get; set; } = true;
    public string? IdentityNum { get; set; }
    public string? CompanyName { get; set; }
    public string? TaxOffice { get; set; }
    public string? TaxNumber { get; set; }
    public bool IsSendAdvertSms { get; set; }
    public bool IsSendAdvertMail { get; set; }
    public bool IsActive { get; set; } = true;
    public string? CreatedIp { get; set; }

    public virtual ICollection<StorefrontCustomerCommunication> Communications { get; set; } = [];
    public virtual ICollection<StorefrontCustomerAddress> Addresses { get; set; } = [];
    public virtual ICollection<StorefrontCustomerSource> Sources { get; set; } = [];
    public virtual StorefrontCustomerDefault? Default { get; set; }
}
