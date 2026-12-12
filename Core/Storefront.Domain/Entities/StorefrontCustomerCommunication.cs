using System;
using Domain.Entities.Common;

namespace Storefront.Domain.Entities;

/// <summary>
/// dbo.StorefrontCustomerCommunications — müşterinin cep telefonu / e-postası.
/// <see cref="NormalizedAddress"/> (cep: 5XXXXXXXXX, e-posta: küçük harf) şirket içinde tekildir; müşteri bununla bulunur.
/// </summary>
public class StorefrontCustomerCommunication : BaseEntity
{
    public Guid CompanyId { get; set; }
    public Guid CustomerId { get; set; }
    public byte CommunicationTypeCode { get; set; }
    public string CommAddress { get; set; } = string.Empty;
    public string NormalizedAddress { get; set; } = string.Empty;
    public bool IsConfirmed { get; set; }
    public DateTime? ConfirmedDate { get; set; }
    public bool CanSendAdvert { get; set; }

    public virtual StorefrontCustomer? Customer { get; set; }
}
