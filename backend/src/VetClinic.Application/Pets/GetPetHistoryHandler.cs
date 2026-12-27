using VetClinic.Application.Appointments;
using VetClinic.Application.Auth;
using VetClinic.Application.Errors;

namespace VetClinic.Application.Pets;

public sealed class GetPetHistoryHandler(IPetStore pets, IAppointmentStore appointments, ICurrentUser currentUser)
{
    /// <summary>
    /// Also answers staff for a deleted pet, whose history stays readable to them (BR-15). A pet owner reads only
    /// the history of their own pets that are not deleted (A14).
    /// </summary>
    public async Task<PetHistory> HandleAsync(Guid petId, CancellationToken cancellationToken)
    {
        var pet = await pets.FindDetailsAsync(petId, cancellationToken);
        if (pet is null || !currentUser.MayRead(pet.OwnerId, pet.IsDeleted))
        {
            throw new NotFoundException("The pet does not exist.");
        }

        return await appointments.GetPetHistoryAsync(petId, cancellationToken);
    }
}
