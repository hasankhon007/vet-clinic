using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using VetClinic.Domain.Appointments;
using VetClinic.Domain.Catalog;

namespace VetClinic.Infrastructure.Persistence.Configurations;

internal sealed class PrescriptionConfiguration : IEntityTypeConfiguration<Prescription>
{
    public void Configure(EntityTypeBuilder<Prescription> builder)
    {
        builder.ToTable(table =>
            table.HasCheckConstraint("CK_Prescriptions_DurationDays", "\"DurationDays\" > 0"));
        builder.Property(prescription => prescription.Id).ValueGeneratedNever();
        builder.Property(prescription => prescription.MedicationName).HasMaxLength(Medication.MaxNameLength);
        builder.Property(prescription => prescription.DosageForm).HasMaxLength(Medication.MaxDosageFormLength);
        builder.Property(prescription => prescription.Dosage).HasMaxLength(Prescription.MaxDosageLength);
        builder.Property(prescription => prescription.Frequency).HasMaxLength(Prescription.MaxFrequencyLength);
        builder.HasOne<Appointment>().WithMany().HasForeignKey(prescription => prescription.AppointmentId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Medication>().WithMany().HasForeignKey(prescription => prescription.MedicationId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
