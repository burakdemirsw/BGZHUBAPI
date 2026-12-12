using System;
using Domain.Entities.Common;

namespace Storefront.Domain.Entities;

/// <summary>dbo.StorefrontCustomerDefaults — müşteri başına varsayılan adres ve iletişim kayıtları.</summary>
public class StorefrontCustomerDefault : BaseEntity
{
    public Guid CustomerId { get; set; }
    public Guid? ShippingAddressId { get; set; }
    public Guid? BillingAddressId { get; set; }
    public Guid? MobileCommunicationId { get; set; }
    public Guid? EmailCommunicationId { get; set; }

    public virtual StorefrontCustomer? Customer { get; set; }
}
