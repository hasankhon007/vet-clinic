using VetClinic.Application.Appointments;
using VetClinic.Application.Errors;
using VetClinic.Application.Transactions;

namespace VetClinic.Application.Pets;

/// <summary>Soft-deletes a pet that has no open appointment (BR-15, BR-16).</summary>
public sealed class DeletePetHandler(
    IPetStore pets, IAppointmentStore appointments, ITransactionRunner transactions, TimeProvider clock)
{
    public Task HandleAsync(Guid petId, CancellationToken cancellationToken) =>
        transactions.RunAsync(() => DeleteAsync(petId, cancellationToken), cancellationToken);

    private async Task DeleteAsync(Guid petId, CancellationToken cancellationToken)
    {
        // Booking locks the same row, so no appointment can be added after the check below.
        var pet = await pets.LockAsync(petId, cancellationToken)
            ?? throw new NotFoundException("The pet does not exist.");
        if (pet.DeletedAt is not null)
        {
            throw new ConflictException("The pet is already deleted.");
        }

        if (await appointments.AnyOpenAsync([petId], cancellationToken))
        {
            throw new ConflictException(
                "The pet has an appointment that is not closed or cancelled, and cannot be deleted.");
        }

        pet.Delete(clock.GetUtcNow());
        await pets.SaveChangesAsync(cancellationToken);
    }
}
