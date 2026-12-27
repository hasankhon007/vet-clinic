using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using VetClinic.Domain.Appointments;
using VetClinic.Domain.Catalog;
using VetClinic.Domain.Users;

namespace VetClinic.Infrastructure.Persistence.Configurations;

internal sealed class PaymentConfiguration : IEntityTypeConfiguration<Payment>
{
    public void Configure(EntityTypeBuilder<Payment> builder)
    {
        builder.ToTable(table => table.HasCheckConstraint("CK_Payments_Amount", "\"Amount\" > 0"));
        builder.Property(payment => payment.Id).ValueGeneratedNever();
        builder.Property(payment => payment.Amount).HasPrecision(12, Price.DecimalPlaces);
        builder.HasOne<Appointment>().WithMany().HasForeignKey(payment => payment.AppointmentId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Employee>().WithMany().HasForeignKey(payment => payment.RecordedById)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
