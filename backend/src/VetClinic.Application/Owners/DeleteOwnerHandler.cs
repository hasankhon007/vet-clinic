using VetClinic.Application.Appointments;
using VetClinic.Application.Errors;
using VetClinic.Application.Pets;
using VetClinic.Application.Transactions;

namespace VetClinic.Application.Owners;

/// <summary>Soft-deletes an owner together with their pets, unless one of them has an open appointment (BR-15, BR-16).</summary>
public sealed class DeleteOwnerHandler(
    IOwnerStore owners,
    IPetStore pets,
    IAppointmentStore appointments,
    ITransactionRunner transactions,
    TimeProvider clock)
{
    public Task HandleAsync(Guid ownerId, CancellationToken cancellationToken) =>
        transactions.RunAsync(() => DeleteAsync(ownerId, cancellationToken), cancellationToken);

    private async Task DeleteAsync(Guid ownerId, CancellationToken cancellationToken)
    {
        // The lock on the owner keeps new pets out, and the locks on the pets keep new appointments out.
        var owner = await owners.LockAsync(ownerId, cancellationToken)
            ?? throw new NotFoundException("The owner does not exist.");
        if (owner.DeletedAt is not null)
        {
            throw new ConflictException("The owner is already deleted.");
        }

        var activePets = await pets.LockActiveOfOwnerAsync(ownerId, cancellationToken);
        if (await appointments.AnyOpenAsync([.. activePets.Select(pet => pet.Id)], cancellationToken))
        {
            throw new ConflictException(
                "The owner has a pet with an appointment that is not closed or cancelled, and cannot be deleted.");
        }

        var now = clock.GetUtcNow();
        foreach (var pet in activePets)
        {
            pet.Delete(now);
        }

        owner.Delete(now);
        // Stores the pets too.
        await owners.SaveChangesAsync(cancellationToken);
    }
}
