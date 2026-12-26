using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using VetClinic.Domain.Catalog;

namespace VetClinic.Infrastructure.Persistence.Configurations;

internal sealed class ServiceConfiguration : IEntityTypeConfiguration<Service>
{
    public const string UniqueCodeIndex = "IX_Services_Code";

    public void Configure(EntityTypeBuilder<Service> builder)
    {
        builder.Property(service => service.Id).ValueGeneratedNever();
        builder.Property(service => service.Code).HasMaxLength(CatalogCode.MaxLength);
        builder.Property(service => service.Name).HasMaxLength(Service.MaxNameLength);
        builder.Property(service => service.Category).HasConversion<string>().HasMaxLength(20);
        builder.Property(service => service.Price).HasPrecision(12, Price.DecimalPlaces);
        builder.HasIndex(service => service.Code, UniqueCodeIndex).IsUnique();
    }
}
