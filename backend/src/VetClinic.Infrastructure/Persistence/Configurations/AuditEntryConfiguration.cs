using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using VetClinic.Domain.Appointments;
using VetClinic.Domain.Audit;
using VetClinic.Domain.Users;

namespace VetClinic.Infrastructure.Persistence.Configurations;

/// <summary>
/// BR-3: a trigger refuses every update and delete. EF Core cannot describe it, so the migration AddAuditEntries
/// creates it with SQL.
/// </summary>
internal sealed class AuditEntryConfiguration : IEntityTypeConfiguration<AuditEntry>
{
    public void Configure(EntityTypeBuilder<AuditEntry> builder)
    {
        builder.Property(entry => entry.Id).UseIdentityAlwaysColumn();
        builder.Property(entry => entry.Action).HasConversion<string>().HasMaxLength(50);
        builder.Property(entry => entry.Reason).HasMaxLength(AuditEntry.MaxReasonLength);
        builder.HasOne<Appointment>().WithMany().HasForeignKey(entry => entry.AppointmentId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<User>().WithMany().HasForeignKey(entry => entry.UserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
