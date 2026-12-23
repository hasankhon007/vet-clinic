using VetClinic.Application.Errors;

namespace VetClinic.Application.Pets;

public sealed class GetPetHandler(IPetStore pets)
{
    public async Task<PetDetails> HandleAsync(Guid petId, CancellationToken cancellationToken) =>
        await pets.FindDetailsAsync(petId, cancellationToken)
            ?? throw new NotFoundException("The pet does not exist.");
}
