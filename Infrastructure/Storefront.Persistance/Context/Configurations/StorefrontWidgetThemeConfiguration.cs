using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Storefront.Domain.Entities;

namespace Storefront.Persistance.Context.Configurations;

internal sealed class StorefrontWidgetThemeConfiguration : IEntityTypeConfiguration<StorefrontWidgetTheme>
{
    public void Configure(EntityTypeBuilder<StorefrontWidgetTheme> entity)
    {
        entity.ToTable("StorefrontWidgetThemes", "dbo");
        entity.HasKey(e => e.Id);
        // StorefrontWidgets.ThemeCode ile aynı uzunluk
        entity.Property(e => e.Code).HasMaxLength(20).IsRequired();
        entity.Property(e => e.Name).HasMaxLength(60).IsRequired();
        entity.Property(e => e.Description).HasMaxLength(200);
        entity.Property(e => e.AccentColor).HasMaxLength(7);
        entity.Property(e => e.Css).IsRequired();
        entity.Property(e => e.SendIcon).HasMaxLength(10).IsRequired();
        entity.Property(e => e.DarkSurface).HasMaxLength(7);
        entity.HasIndex(e => e.Code).IsUnique();
    }
}
