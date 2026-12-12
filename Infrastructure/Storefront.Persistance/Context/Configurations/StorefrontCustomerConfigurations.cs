using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Storefront.Domain.Entities;

namespace Storefront.Persistance.Context.Configurations;

internal sealed class StorefrontCustomerConfiguration : IEntityTypeConfiguration<StorefrontCustomer>
{
    public void Configure(EntityTypeBuilder<StorefrontCustomer> entity)
    {
        entity.ToTable("StorefrontCustomers", "dbo");
        entity.HasKey(e => e.Id);
        entity.Property(e => e.FirstName).HasMaxLength(100).IsRequired();
        entity.Property(e => e.LastName).HasMaxLength(100).IsRequired();
        entity.Property(e => e.IdentityNum).HasMaxLength(20);
        entity.Property(e => e.CompanyName).HasMaxLength(200);
        entity.Property(e => e.TaxOffice).HasMaxLength(100);
        entity.Property(e => e.TaxNumber).HasMaxLength(20);
        entity.Property(e => e.CreatedIp).HasMaxLength(45);

        entity.HasMany(e => e.Communications).WithOne(c => c.Customer).HasForeignKey(c => c.CustomerId).OnDelete(DeleteBehavior.Cascade);
        entity.HasMany(e => e.Addresses).WithOne(a => a.Customer).HasForeignKey(a => a.CustomerId).OnDelete(DeleteBehavior.Cascade);
        entity.HasMany(e => e.Sources).WithOne(s => s.Customer).HasForeignKey(s => s.CustomerId).OnDelete(DeleteBehavior.Cascade);
        entity.HasOne(e => e.Default).WithOne(d => d.Customer).HasForeignKey<StorefrontCustomerDefault>(d => d.CustomerId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class StorefrontCustomerCommunicationConfiguration : IEntityTypeConfiguration<StorefrontCustomerCommunication>
{
    public void Configure(EntityTypeBuilder<StorefrontCustomerCommunication> entity)
    {
        entity.ToTable("StorefrontCustomerCommunications", "dbo");
        entity.HasKey(e => e.Id);
        entity.Property(e => e.CommAddress).HasMaxLength(150).IsRequired();
        entity.Property(e => e.NormalizedAddress).HasMaxLength(150).IsRequired();
        entity.HasIndex(e => new { e.CompanyId, e.CommunicationTypeCode, e.NormalizedAddress }).IsUnique();
    }
}

internal sealed class StorefrontCustomerAddressConfiguration : IEntityTypeConfiguration<StorefrontCustomerAddress>
{
    public void Configure(EntityTypeBuilder<StorefrontCustomerAddress> entity)
    {
        entity.ToTable("StorefrontCustomerAddresses", "dbo");
        entity.HasKey(e => e.Id);
        entity.Property(e => e.Title).HasMaxLength(50);
        entity.Property(e => e.RecipientFirstName).HasMaxLength(100).IsRequired();
        entity.Property(e => e.RecipientLastName).HasMaxLength(100).IsRequired();
        entity.Property(e => e.RecipientPhone).HasMaxLength(20);
        entity.Property(e => e.CountryCode).HasMaxLength(5).IsRequired();
        entity.Property(e => e.CityName).HasMaxLength(100).IsRequired();
        entity.Property(e => e.DistrictName).HasMaxLength(100).IsRequired();
        entity.Property(e => e.QuarterName).HasMaxLength(150);
        entity.Property(e => e.Address).HasMaxLength(500).IsRequired();
        entity.Property(e => e.ZipCode).HasMaxLength(10);
        entity.Property(e => e.AddressHash).HasMaxLength(64).IsFixedLength().IsUnicode(false).IsRequired();

        entity.HasMany(e => e.Sources).WithOne(s => s.Address).HasForeignKey(s => s.AddressId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class StorefrontCustomerDefaultConfiguration : IEntityTypeConfiguration<StorefrontCustomerDefault>
{
    public void Configure(EntityTypeBuilder<StorefrontCustomerDefault> entity)
    {
        entity.ToTable("StorefrontCustomerDefaults", "dbo");
        entity.HasKey(e => e.Id);
        entity.HasIndex(e => e.CustomerId).IsUnique();
    }
}

internal sealed class StorefrontCustomerSourceConfiguration : IEntityTypeConfiguration<StorefrontCustomerSource>
{
    public void Configure(EntityTypeBuilder<StorefrontCustomerSource> entity)
    {
        entity.ToTable("StorefrontCustomerSources", "dbo");
        entity.HasKey(e => e.Id);
        entity.Property(e => e.SourceProvider).HasMaxLength(30).IsRequired();
        entity.Property(e => e.ExternalCustomerId).HasMaxLength(50).IsRequired();
        entity.HasIndex(e => new { e.CustomerId, e.CompanyExtensionId }).IsUnique();
        entity.HasIndex(e => new { e.CompanyExtensionId, e.ExternalCustomerId }).IsUnique();
    }
}

internal sealed class StorefrontCustomerAddressSourceConfiguration : IEntityTypeConfiguration<StorefrontCustomerAddressSource>
{
    public void Configure(EntityTypeBuilder<StorefrontCustomerAddressSource> entity)
    {
        entity.ToTable("StorefrontCustomerAddressSources", "dbo");
        entity.HasKey(e => e.Id);
        entity.Property(e => e.ExternalAddressId).HasMaxLength(50).IsRequired();
        entity.HasIndex(e => new { e.AddressId, e.CompanyExtensionId }).IsUnique();
    }
}
