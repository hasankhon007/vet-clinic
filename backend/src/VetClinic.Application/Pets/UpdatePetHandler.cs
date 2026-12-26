using VetClinic.Application.Errors;
using VetClinic.Domain.Clinic;

namespace VetClinic.Application.Pets;

public sealed class UpdatePetHandler(IPetStore pets, ClinicTimeZone clinic, TimeProvider clock)
{
    public async Task<PetDetails> HandleAsync(Guid petId, PetFields input, CancellationToken cancellationToken)
    {
        var pet = await pets.FindAsync(petId, cancellationToken)
            ?? throw new NotFoundException("The pet does not exist.");

        var today = clinic.DateOf(clock.GetUtcNow());
        var errors = new Dictionary<string, string[]>();
        var checkedPet = PetInput.Check(input, today, errors) ?? throw new ValidationException(errors);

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
            checkedPet.ChipNumber,
            today);
        await pets.SaveChangesAsync(cancellationToken);

        return await pets.FindDetailsAsync(petId, cancellationToken)
            ?? throw new NotFoundException("The pet does not exist.");
    }
}
