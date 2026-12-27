using VetClinic.Application.Auth;
using VetClinic.Application.Errors;

namespace VetClinic.Application.Pets;

public sealed class GetPetHandler(IPetStore pets, ICurrentUser currentUser)
{
    public async Task<PetDetails> HandleAsync(Guid petId, CancellationToken cancellationToken)
    {
        var pet = await pets.FindDetailsAsync(petId, cancellationToken);

        return pet is not null && currentUser.MayRead(pet.OwnerId, pet.IsDeleted)
            ? pet
            : throw new NotFoundException("The pet does not exist.");
    }
}
