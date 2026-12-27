using System.Diagnostics.CodeAnalysis;

namespace VetClinic.Domain.Pets;

/// <summary>An animal that belongs to one owner for good (A18).</summary>
public sealed class Pet
{
    public const int MaxNameLength = 200;
    public const int MaxBreedLength = 200;
    public const int MaxColoringLength = 200;

    public Pet(
        Guid ownerId,
        string name,
        Species species,
        string breed,
        Sex sex,
        DateOnly dateOfBirth,
        string coloring,
        DateOnly today,
        string? chipNumber = null)
    {
        if (ownerId == Guid.Empty)
        {
            throw new ArgumentException("A pet has an owner.", nameof(ownerId));
        }

        Id = Guid.NewGuid();
        OwnerId = ownerId;
        Update(name, species, breed, sex, dateOfBirth, coloring, chipNumber, today);
    }

    // Used by EF Core, so that stored values are not checked again when they are read.
    private Pet()
    {
        Name = string.Empty;
        Breed = string.Empty;
        Coloring = string.Empty;
    }

    public Guid Id { get; private set; }

    public Guid OwnerId { get; private set; }

    public string Name { get; private set; }

    public Species Species { get; private set; }

    public string Breed { get; private set; }

    public Sex Sex { get; private set; }

    public DateOnly DateOfBirth { get; private set; }

    public string Coloring { get; private set; }

    /// <summary>Always in the form that <see cref="ChipNumber"/> produces.</summary>
    public string? ChipNumber { get; private set; }

    /// <summary>Set when the pet is soft-deleted (BR-15).</summary>
    public DateTimeOffset? DeletedAt { get; private set; }

    /// <summary>BR-21: a pet cannot be born later than today in the clinic time zone.</summary>
    public static bool MayBeBornOn(DateOnly dateOfBirth, DateOnly today) => dateOfBirth <= today;

    /// <summary>Changes everything but the owner.</summary>
    /// <param name="today">The current date in the clinic time zone.</param>
    [MemberNotNull(nameof(Name), nameof(Breed), nameof(Coloring))]
    public void Update(
        string name,
        Species species,
        string breed,
        Sex sex,
        DateOnly dateOfBirth,
        string coloring,
        string? chipNumber,
        DateOnly today)
    {
        ThrowIfDeleted();
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentException.ThrowIfNullOrWhiteSpace(breed);
        ArgumentException.ThrowIfNullOrWhiteSpace(coloring);
        if (!Enum.IsDefined(species))
        {
            throw new ArgumentOutOfRangeException(nameof(species));
        }

        if (!Enum.IsDefined(sex))
        {
            throw new ArgumentOutOfRangeException(nameof(sex));
        }

        if (!MayBeBornOn(dateOfBirth, today))
        {
            throw new ArgumentOutOfRangeException(nameof(dateOfBirth));
        }

        Name = name.Trim();
        Species = species;
        Breed = breed.Trim();
        Sex = sex;
        DateOfBirth = dateOfBirth;
        Coloring = coloring.Trim();
        ChipNumber = Pets.ChipNumber.Normalize(chipNumber);
    }

    /// <summary>Deletes the pet for good. The record stays, so that past appointments can still be read (BR-15).</summary>
    public void Delete(DateTimeOffset now)
    {
        ThrowIfDeleted();
        DeletedAt = now.ToUniversalTime();
    }

    private void ThrowIfDeleted()
    {
        if (DeletedAt is not null)
        {
            throw new InvalidOperationException("A deleted pet cannot be changed.");
        }
    }
}
