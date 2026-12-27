using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using VetClinic.Domain.Appointments;
using VetClinic.Domain.Catalog;
using VetClinic.Domain.Users;

namespace VetClinic.Infrastructure.Persistence.Configurations;

internal sealed class LineItemConfiguration : IEntityTypeConfiguration<LineItem>
{
    public void Configure(EntityTypeBuilder<LineItem> builder)
    {
        builder.ToTable(table =>
        {
            table.HasCheckConstraint(
                "CK_LineItems_ServiceOrMedication", """num_nonnulls("ServiceId", "MedicationId") = 1""");
            table.HasCheckConstraint("CK_LineItems_Quantity", "\"Quantity\" > 0");
        });
        builder.Property(item => item.Id).ValueGeneratedNever();
        builder.Property(item => item.Name)
            .HasMaxLength(Math.Max(Service.MaxNameLength, Medication.MaxNameLength));
        builder.Property(item => item.Quantity).HasPrecision(12, Quantity.DecimalPlaces);
        builder.Property(item => item.UnitPrice).HasPrecision(12, Price.DecimalPlaces);
        builder.HasOne<Appointment>().WithMany().HasForeignKey(item => item.AppointmentId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Service>().WithMany().HasForeignKey(item => item.ServiceId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Medication>().WithMany().HasForeignKey(item => item.MedicationId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Employee>().WithMany().HasForeignKey(item => item.PerformerId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
