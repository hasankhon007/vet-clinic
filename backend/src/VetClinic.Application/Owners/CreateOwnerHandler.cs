using VetClinic.Application.Errors;
using VetClinic.Domain.Owners;

namespace VetClinic.Application.Owners;

public sealed class CreateOwnerHandler(IOwnerStore owners)
{
    public async Task<OwnerDetails> HandleAsync(OwnerFields input, CancellationToken cancellationToken)
    {
        var phone = OwnerInput.Check(input);
        if (await owners.IsPhoneInUseAsync(phone, exceptOwnerId: null, cancellationToken))
        {
            throw new ConflictException("This phone number belongs to another owner.");
        }

        // The check above means that the full name is present.
        var owner = new Owner(input.FullName!, phone, input.Email);
        await owners.AddAsync(owner, cancellationToken);

        return new OwnerDetails(owner.Id, owner.FullName, owner.Phone, owner.Email, LoginEmail: null, IsDeleted: false);
    }
}
