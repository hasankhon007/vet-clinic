using VetClinic.Application.Errors;
using VetClinic.Application.Owners;
using VetClinic.Application.Transactions;
using VetClinic.Domain.Clinic;
using VetClinic.Domain.Pets;

namespace VetClinic.Application.Pets;

public sealed class CreatePetHandler(
    IPetStore pets, IOwnerStore owners, ITransactionRunner transactions, ClinicTimeZone clinic, TimeProvider clock)
{
    public async Task<PetDetails> HandleAsync(Guid? ownerId, PetFields input, CancellationToken cancellationToken)
    {
        var petId = Guid.Empty;
        await transactions.RunAsync(
            async () => petId = await CreateAsync(ownerId, input, cancellationToken), cancellationToken);

        return await pets.FindDetailsAsync(petId, cancellationToken)
            ?? throw new NotFoundException("The pet does not exist.");
    }

    private async Task<Guid> CreateAsync(Guid? ownerId, PetFields input, CancellationToken cancellationToken)
    {
        // Locked, so that no active pet can end up under a deleted owner (BR-16).
        var owner = ownerId is { } id ? await owners.LockAsync(id, cancellationToken) : null;
        var today = clinic.DateOf(clock.GetUtcNow());
        var errors = new Dictionary<string, string[]>();
        if (owner is null)
        {
            errors["ownerId"] = ["Choose an existing owner."];
        }

        var checkedPet = PetInput.Check(input, today, errors);
        if (checkedPet is null || errors.Count > 0)
        {
            throw new ValidationException(errors);
        }

        // No error means that the owner exists.
        if (owner!.DeletedAt is not null)
        {
            throw new ConflictException("The owner is deleted and cannot get a pet.");
        }

        if (checkedPet.ChipNumber is { } chipNumber
            && await pets.IsChipNumberInUseAsync(chipNumber, exceptPetId: null, cancellationToken))
        {
            throw new ConflictException("This chip number belongs to another pet.");
        }

        var pet = new Pet(
            owner.Id,
            checkedPet.Name,
            checkedPet.Species,
            checkedPet.Breed,
            checkedPet.Sex,
            checkedPet.DateOfBirth,
            checkedPet.Coloring,
            today,
            checkedPet.ChipNumber);
        await pets.AddAsync(pet, cancellationToken);

        return pet.Id;
    }
}
