using VetClinic.Application.Appointments;
using VetClinic.Application.Errors;

namespace VetClinic.Application.Pets;

public sealed class GetPetHistoryHandler(IPetStore pets, IAppointmentStore appointments)
{
    /// <summary>Also answers for a deleted pet, whose history stays readable by staff (BR-15).</summary>
    public async Task<PetHistory> HandleAsync(Guid petId, CancellationToken cancellationToken)
    {
        if (await pets.FindDetailsAsync(petId, cancellationToken) is null)
        {
            throw new NotFoundException("The pet does not exist.");
        }

        return await appointments.GetPetHistoryAsync(petId, cancellationToken);
    }
}
