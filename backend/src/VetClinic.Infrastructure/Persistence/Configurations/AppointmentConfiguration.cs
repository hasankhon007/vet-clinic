using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using VetClinic.Domain.Appointments;
using VetClinic.Domain.Pets;
using VetClinic.Domain.Users;

namespace VetClinic.Infrastructure.Persistence.Configurations;

internal sealed class AppointmentConfiguration : IEntityTypeConfiguration<Appointment>
{
    /// <summary>
    /// BR-4. EF Core cannot describe an exclusion constraint, so the migration AddAppointments creates it with SQL.
    /// </summary>
    public const string NoOverlapConstraint = "EX_Appointments_NoOverlap";

    public void Configure(EntityTypeBuilder<Appointment> builder)
    {
        builder.Property(appointment => appointment.Id).ValueGeneratedNever();
        builder.Property(appointment => appointment.Complaint).HasMaxLength(Appointment.MaxComplaintLength);
        builder.Property(appointment => appointment.Weight).HasPrecision(8, 3);
        builder.Property(appointment => appointment.Status).HasConversion<string>().HasMaxLength(20);
        builder.HasOne<Pet>().WithMany().HasForeignKey(appointment => appointment.PetId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Employee>().WithMany().HasForeignKey(appointment => appointment.VeterinarianId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Employee>().WithMany().HasForeignKey(appointment => appointment.AdministratorId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
