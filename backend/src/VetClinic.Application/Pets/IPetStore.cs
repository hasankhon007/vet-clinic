using VetClinic.Domain.Pets;

namespace VetClinic.Application.Pets;

/// <summary>Reads and stores pets. Implemented in Infrastructure.</summary>
public interface IPetStore
{
    /// <summary>
    /// Pets whose name contains the text, ignoring case, or whose chip number is the given one (A8).
    /// A null text does not narrow the list, and a null owner ID lists the pets of every owner.
    /// </summary>
    /// <param name="chipNumber">The text as a stored chip number, or null when nothing is left of it.</param>
    Task<IReadOnlyList<PetDetails>> SearchAsync(
        string? text, string? chipNumber, Guid? ownerId, CancellationToken cancellationToken);

    Task<PetDetails?> FindDetailsAsync(Guid petId, CancellationToken cancellationToken);

    /// <summary>The pet to change. <see cref="SaveChangesAsync"/> stores the changes.</summary>
    Task<Pet?> FindAsync(Guid petId, CancellationToken cancellationToken);

    Task<bool> OwnerExistsAsync(Guid ownerId, CancellationToken cancellationToken);

    /// <summary>Whether an active pet other than the excepted one has this chip number (BR-14).</summary>
    Task<bool> IsChipNumberInUseAsync(string chipNumber, Guid? exceptPetId, CancellationToken cancellationToken);

    /// <exception cref="Errors.ConflictException">Another active pet has the chip number.</exception>
    Task AddAsync(Pet pet, CancellationToken cancellationToken);

    /// <exception cref="Errors.ConflictException">Another active pet has the chip number.</exception>
    Task SaveChangesAsync(CancellationToken cancellationToken);
}
