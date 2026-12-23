using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using VetClinic.Domain.Owners;
using VetClinic.Domain.Users;

namespace VetClinic.Infrastructure.Persistence.Configurations;

internal sealed class OwnerConfiguration : IEntityTypeConfiguration<Owner>
{
    public const string UniqueActivePhoneIndex = "IX_Owners_Phone_Active";

    public void Configure(EntityTypeBuilder<Owner> builder)
    {
        builder.Property(owner => owner.Id).ValueGeneratedNever();
        builder.Property(owner => owner.FullName).HasMaxLength(Owner.MaxFullNameLength);
        builder.Property(owner => owner.Phone).HasMaxLength(PhoneNumber.MaxLength);
        builder.Property(owner => owner.Email).HasMaxLength(User.MaxEmailLength);
        // Stops two simultaneous requests from each giving the owner a login.
        builder.Property(owner => owner.UserId).IsConcurrencyToken();
        builder.HasOne<User>().WithOne().HasForeignKey<Owner>(owner => owner.UserId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(owner => owner.Phone, "IX_Owners_Phone");
        // BR-13: unique among active owners only.
        builder.HasIndex(owner => owner.Phone, UniqueActivePhoneIndex)
            .IsUnique()
            .HasFilter("\"DeletedAt\" IS NULL");
    }
}
