using VetClinic.Domain.Owners;
using VetClinic.Domain.Users;

namespace VetClinic.Application.Owners;

/// <summary>Reads and stores owners and their logins. Implemented in Infrastructure.</summary>
public interface IOwnerStore
{
    /// <summary>
    /// Active owners whose name contains the text, ignoring case, or whose phone is the given one (A8).
    /// A null text lists every active owner. A given owner ID narrows the list to that owner.
    /// </summary>
    /// <param name="phone">The text as a stored phone number, or null when it is not one.</param>
    Task<IReadOnlyList<OwnerDetails>> SearchAsync(
        string? text, string? phone, Guid? onlyOwnerId, CancellationToken cancellationToken);

    /// <summary>Also finds a deleted owner (A19).</summary>
    Task<OwnerDetails?> FindDetailsAsync(Guid ownerId, CancellationToken cancellationToken);

    /// <summary>
    /// The owner to change, also a deleted one, with its row locked until the transaction ends. Every command that
    /// changes an owner or gives them a pet calls this first, inside <see cref="Transactions.ITransactionRunner"/>,
    /// so that the owner cannot be deleted meanwhile. <see cref="SaveChangesAsync"/> stores the changes.
    /// </summary>
    Task<Owner?> LockAsync(Guid ownerId, CancellationToken cancellationToken);

    /// <summary>Whether an active owner other than the excepted one has this phone number (BR-13).</summary>
    Task<bool> IsPhoneInUseAsync(string phone, Guid? exceptOwnerId, CancellationToken cancellationToken);

    /// <exception cref="Errors.ConflictException">Another active owner has the phone number.</exception>
    Task AddAsync(Owner owner, CancellationToken cancellationToken);

    /// <summary>Stores a new account together with the changes of the owner it is linked to.</summary>
    /// <exception cref="Errors.ConflictException">
    /// The email is already used, or the owner was changed by another request.
    /// </exception>
    Task AddLoginAsync(User user, CancellationToken cancellationToken);

    /// <exception cref="Errors.ConflictException">
    /// Another active owner has the phone number, or the owner was changed by another request.
    /// </exception>
    Task SaveChangesAsync(CancellationToken cancellationToken);
}
