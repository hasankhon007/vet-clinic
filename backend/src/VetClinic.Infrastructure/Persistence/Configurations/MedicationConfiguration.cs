using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using VetClinic.Domain.Catalog;

namespace VetClinic.Infrastructure.Persistence.Configurations;

internal sealed class MedicationConfiguration : IEntityTypeConfiguration<Medication>
{
    public const string UniqueSkuIndex = "IX_Medications_Sku";

    public void Configure(EntityTypeBuilder<Medication> builder)
    {
        builder.Property(medication => medication.Id).ValueGeneratedNever();
        builder.Property(medication => medication.Sku).HasMaxLength(CatalogCode.MaxLength);
        builder.Property(medication => medication.Name).HasMaxLength(Medication.MaxNameLength);
        builder.Property(medication => medication.DosageForm).HasMaxLength(Medication.MaxDosageFormLength);
        builder.Property(medication => medication.PurchasePrice).HasPrecision(12, Price.DecimalPlaces);
        builder.Property(medication => medication.SalePrice).HasPrecision(12, Price.DecimalPlaces);
        builder.HasIndex(medication => medication.Sku, UniqueSkuIndex).IsUnique();
    }
}
