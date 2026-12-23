using VetClinic.Application.Errors;

namespace VetClinic.Application.Pets;

public sealed class UpdatePetHandler(IPetStore pets)
{
    public async Task<PetDetails> HandleAsync(Guid petId, PetFields input, CancellationToken cancellationToken)
    {
        var pet = await pets.FindAsync(petId, cancellationToken)
            ?? throw new NotFoundException("The pet does not exist.");

        var errors = new Dictionary<string, string[]>();
        var checkedPet = PetInput.Check(input, errors) ?? throw new ValidationException(errors);

        if (checkedPet.ChipNumber is { } chipNumber
            && await pets.IsChipNumberInUseAsync(chipNumber, petId, cancellationToken))
        {
            throw new ConflictException("This chip number belongs to another pet.");
        }

        pet.Update(
            checkedPet.Name,
            checkedPet.Species,
            checkedPet.Breed,
            checkedPet.Sex,
            checkedPet.DateOfBirth,
            checkedPet.Coloring,
            checkedPet.ChipNumber);
        await pets.SaveChangesAsync(cancellationToken);

        return await pets.FindDetailsAsync(petId, cancellationToken)
            ?? throw new NotFoundException("The pet does not exist.");
    }
}
