using VetClinic.Application.Errors;
using VetClinic.Domain.Clinic;
using VetClinic.Domain.Pets;

namespace VetClinic.Application.Pets;

public sealed class CreatePetHandler(IPetStore pets, ClinicTimeZone clinic, TimeProvider clock)
{
    public async Task<PetDetails> HandleAsync(Guid? ownerId, PetFields input, CancellationToken cancellationToken)
    {
        var today = clinic.DateOf(clock.GetUtcNow());
        var errors = new Dictionary<string, string[]>();
        if (ownerId is not { } owner || !await pets.OwnerExistsAsync(owner, cancellationToken))
        {
            errors["ownerId"] = ["Choose an existing owner."];
        }

        var checkedPet = PetInput.Check(input, today, errors);
        if (checkedPet is null || errors.Count > 0)
        {
            throw new ValidationException(errors);
        }

        if (checkedPet.ChipNumber is { } chipNumber
            && await pets.IsChipNumberInUseAsync(chipNumber, exceptPetId: null, cancellationToken))
        {
            throw new ConflictException("This chip number belongs to another pet.");
        }

        // No error means that the owner ID is present.
        var pet = new Pet(
            ownerId!.Value,
            checkedPet.Name,
            checkedPet.Species,
            checkedPet.Breed,
            checkedPet.Sex,
            checkedPet.DateOfBirth,
            checkedPet.Coloring,
            today,
            checkedPet.ChipNumber);
        await pets.AddAsync(pet, cancellationToken);

        return await pets.FindDetailsAsync(pet.Id, cancellationToken)
            ?? throw new NotFoundException("The pet does not exist.");
    }
}
