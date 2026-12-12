using System;
using System.Collections.Generic;
using Domain.Entities.Common;

namespace Storefront.Domain.Entities;

/// <summary>
/// dbo.StorefrontCustomerAddresses — teslimat / fatura adresi. <see cref="AddressHash"/> aynı adresin
/// ikinci kez açılmasını önler.
/// </summary>
public class StorefrontCustomerAddress : BaseEntity
{
    public Guid CompanyId { get; set; }
    public Guid CustomerId { get; set; }
    public byte AddressTypeCode { get; set; }
    public string? Title { get; set; }
    public string RecipientFirstName { get; set; } = string.Empty;
    public string RecipientLastName { get; set; } = string.Empty;
    public string? RecipientPhone { get; set; }
    public string CountryCode { get; set; } = "TR";
    public string CityName { get; set; } = string.Empty;
    public string DistrictName { get; set; } = string.Empty;
    public string? QuarterName { get; set; }
    public string Address { get; set; } = string.Empty;
    public string? ZipCode { get; set; }
    public string AddressHash { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;

    public virtual StorefrontCustomer? Customer { get; set; }
    public virtual ICollection<StorefrontCustomerAddressSource> Sources { get; set; } = [];
}
