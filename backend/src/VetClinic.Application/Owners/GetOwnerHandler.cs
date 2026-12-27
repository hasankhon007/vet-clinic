using VetClinic.Application.Auth;
using VetClinic.Application.Errors;

namespace VetClinic.Application.Owners;

public sealed class GetOwnerHandler(IOwnerStore owners, ICurrentUser currentUser)
{
    public async Task<OwnerDetails> HandleAsync(Guid ownerId, CancellationToken cancellationToken)
    {
        var owner = await owners.FindDetailsAsync(ownerId, cancellationToken);

        // BR-19: another owner's record is answered like one that does not exist.
        return owner is not null && currentUser.MayRead(owner.Id, owner.IsDeleted)
            ? owner
            : throw new NotFoundException("The owner does not exist.");
    }
}
