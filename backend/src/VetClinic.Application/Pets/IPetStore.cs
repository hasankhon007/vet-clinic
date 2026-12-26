using VetClinic.Domain.Pets;

namespace VetClinic.Application.Pets;

/// <summary>Reads and stores pets. Implemented in Infrastructure.</summary>
public interface IPetStore
{
    /// <summary>
    /// Active pets whose name contains the text, ignoring case, or whose chip number is the given one (A8).
    /// A null text does not narrow the list, and a null owner ID lists the active pets of every owner.
    /// </summary>
    /// <param name="chipNumber">The text as a stored chip number, or null when nothing is left of it.</param>
    Task<IReadOnlyList<PetDetails>> SearchAsync(
        string? text, string? chipNumber, Guid? ownerId, CancellationToken cancellationToken);

    /// <summary>Also finds a deleted pet (A19).</summary>
    Task<PetDetails?> FindDetailsAsync(Guid petId, CancellationToken cancellationToken);

    /// <summary>
    /// The pet to change or to book, also a deleted one, with its row locked until the transaction ends, so that it
    /// cannot be deleted meanwhile. To be called inside <see cref="Transactions.ITransactionRunner"/>.
    /// <see cref="SaveChangesAsync"/> stores the changes.
    /// </summary>
    Task<Pet?> LockAsync(Guid petId, CancellationToken cancellationToken);

    /// <summary>
    /// The pets of an owner that are not deleted, locked in the same way. The owner is locked first, so that no pet
    /// can be added.
    /// </summary>
    Task<IReadOnlyList<Pet>> LockActiveOfOwnerAsync(Guid ownerId, CancellationToken cancellationToken);

    /// <summary>Whether an active pet other than the excepted one has this chip number (BR-14).</summary>
    Task<bool> IsChipNumberInUseAsync(string chipNumber, Guid? exceptPetId, CancellationToken cancellationToken);

    /// <exception cref="Errors.ConflictException">Another active pet has the chip number.</exception>
    Task AddAsync(Pet pet, CancellationToken cancellationToken);

    /// <exception cref="Errors.ConflictException">Another active pet has the chip number.</exception>
    Task SaveChangesAsync(CancellationToken cancellationToken);
}
