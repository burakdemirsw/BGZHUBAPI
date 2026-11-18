using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Wms.Domain.Entities;

namespace Wms.Persistance.Context.Configurations
{
    /// <summary>dbo.WmsOrderShipments (Migrations/Wms/2026-11-18/AddWmsOrderShipments.sql).</summary>
    public sealed class WmsOrderShipmentConfiguration : IEntityTypeConfiguration<WmsOrderShipment>
    {
        public void Configure(EntityTypeBuilder<WmsOrderShipment> builder)
        {
            builder.ToTable("WmsOrderShipments", "dbo");
            builder.HasKey(e => e.Id);
            builder.Property(e => e.CompanyId).IsRequired();
            builder.Property(e => e.ExtensionCode).HasMaxLength(50).IsRequired();
            builder.Property(e => e.OrderNumber).HasMaxLength(100).IsRequired();
            builder.Property(e => e.CargoExtensionId).IsRequired();
            builder.Property(e => e.ReferenceNumber).HasMaxLength(50).IsRequired();
            builder.Property(e => e.TrackingNumber).HasMaxLength(100);
            builder.Property(e => e.TrackingUrl).HasMaxLength(500);
            builder.Property(e => e.PaymentType).IsRequired();
            builder.Property(e => e.IsCashOnDelivery).IsRequired();
            builder.Property(e => e.CodAmount).HasPrecision(18, 2).IsRequired();
            builder.Property(e => e.PieceCount).IsRequired();
            builder.Property(e => e.Desi).IsRequired();
            builder.Property(e => e.Kg).IsRequired();
            builder.Property(e => e.IsCancelled).IsRequired();
            builder.Property(e => e.CreatedIp).HasMaxLength(45);
            builder.Property(e => e.CreatedUserId).IsRequired();
            builder.Property(e => e.LastUpdatedUserId).IsRequired();
            builder.HasIndex(e => new { e.CompanyId, e.ReferenceNumber }).IsUnique();
            builder.HasIndex(e => new { e.CompanyId, e.ExtensionCode, e.OrderNumber });
        }
    }
}
