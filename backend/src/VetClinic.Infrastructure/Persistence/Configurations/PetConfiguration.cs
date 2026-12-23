using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using VetClinic.Domain.Owners;
using VetClinic.Domain.Pets;

namespace VetClinic.Infrastructure.Persistence.Configurations;

internal sealed class PetConfiguration : IEntityTypeConfiguration<Pet>
{
    public const string UniqueActiveChipNumberIndex = "IX_Pets_ChipNumber_Active";

    public void Configure(EntityTypeBuilder<Pet> builder)
    {
        builder.Property(pet => pet.Id).ValueGeneratedNever();
        builder.Property(pet => pet.Name).HasMaxLength(Pet.MaxNameLength);
        builder.Property(pet => pet.Species).HasConversion<string>().HasMaxLength(20);
        builder.Property(pet => pet.Breed).HasMaxLength(Pet.MaxBreedLength);
        builder.Property(pet => pet.Sex).HasConversion<string>().HasMaxLength(20);
        builder.Property(pet => pet.Coloring).HasMaxLength(Pet.MaxColoringLength);
        builder.Property(pet => pet.ChipNumber).HasMaxLength(ChipNumber.MaxLength);
        builder.HasOne<Owner>().WithMany().HasForeignKey(pet => pet.OwnerId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(pet => pet.ChipNumber, "IX_Pets_ChipNumber");
        // BR-14: unique among active pets only. Pets without a chip number have null, which never collides.
        builder.HasIndex(pet => pet.ChipNumber, UniqueActiveChipNumberIndex)
            .IsUnique()
            .HasFilter("\"DeletedAt\" IS NULL");
        // A trigram index serves a search for any part of the name.
        builder.HasIndex(pet => pet.Name, "IX_Pets_Name")
            .HasMethod("gin")
            .HasOperators("gin_trgm_ops");
    }
}
