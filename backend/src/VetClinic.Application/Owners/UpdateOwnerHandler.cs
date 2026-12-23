using VetClinic.Application.Errors;

namespace VetClinic.Application.Owners;

public sealed class UpdateOwnerHandler(IOwnerStore owners)
{
    public async Task<OwnerDetails> HandleAsync(Guid ownerId, OwnerFields input, CancellationToken cancellationToken)
    {
        var owner = await owners.FindAsync(ownerId, cancellationToken)
            ?? throw new NotFoundException("The owner does not exist.");

        var phone = OwnerInput.Check(input);
        if (await owners.IsPhoneInUseAsync(phone, ownerId, cancellationToken))
        {
            throw new ConflictException("This phone number belongs to another owner.");
        }

        // The check above means that the full name is present.
        owner.Update(input.FullName!, phone, input.Email);
        await owners.SaveChangesAsync(cancellationToken);

        return await owners.FindDetailsAsync(ownerId, cancellationToken)
            ?? throw new NotFoundException("The owner does not exist.");
    }
}
