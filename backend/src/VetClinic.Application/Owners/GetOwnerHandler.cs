using VetClinic.Application.Errors;

namespace VetClinic.Application.Owners;

public sealed class GetOwnerHandler(IOwnerStore owners)
{
    public async Task<OwnerDetails> HandleAsync(Guid ownerId, CancellationToken cancellationToken) =>
        await owners.FindDetailsAsync(ownerId, cancellationToken)
            ?? throw new NotFoundException("The owner does not exist.");
}
