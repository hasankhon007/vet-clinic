using VetClinic.Application.Errors;
using VetClinic.Application.Transactions;

namespace VetClinic.Application.Owners;

public sealed class UpdateOwnerHandler(IOwnerStore owners, ITransactionRunner transactions)
{
    public async Task<OwnerDetails> HandleAsync(Guid ownerId, OwnerFields input, CancellationToken cancellationToken)
    {
        await transactions.RunAsync(() => UpdateAsync(ownerId, input, cancellationToken), cancellationToken);

        return await owners.FindDetailsAsync(ownerId, cancellationToken)
            ?? throw new NotFoundException("The owner does not exist.");
    }

    private async Task UpdateAsync(Guid ownerId, OwnerFields input, CancellationToken cancellationToken)
    {
        var owner = await owners.LockAsync(ownerId, cancellationToken)
            ?? throw new NotFoundException("The owner does not exist.");
        if (owner.DeletedAt is not null)
        {
            throw new ConflictException("The owner is deleted and cannot be changed.");
        }

        var phone = OwnerInput.Check(input);
        if (await owners.IsPhoneInUseAsync(phone, ownerId, cancellationToken))
        {
            throw new ConflictException("This phone number belongs to another owner.");
        }

        // The check above means that the full name is present.
        owner.Update(input.FullName!, phone, input.Email);
        await owners.SaveChangesAsync(cancellationToken);
    }
}
