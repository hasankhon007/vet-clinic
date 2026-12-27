namespace VetClinic.Infrastructure.Persistence.Seeding;

/// <summary>
/// The client records seeded in Development, so that the access limits of a pet owner can be seen. Their IDs are
/// fixed, which is how a later start finds them, also after they were edited or deleted.
/// </summary>
public static class DevelopmentRecords
{
    /// <summary>The pet of the seeded pet owner.</summary>
    public static readonly Guid PetId = new("5eed0000-0000-4000-8000-000000000001");

    /// <summary>The past, closed appointment of that pet.</summary>
    public static readonly Guid AppointmentId = new("5eed0000-0000-4000-8000-000000000002");

    /// <summary>A second owner, who has no login.</summary>
    public static readonly Guid OtherOwnerId = new("5eed0000-0000-4000-8000-000000000003");

    public static readonly Guid OtherPetId = new("5eed0000-0000-4000-8000-000000000004");
}
