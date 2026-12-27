using VetClinic.Application.Auth;
using VetClinic.Application.Errors;

namespace VetClinic.Application.Appointments;

public sealed class GetAppointmentHandler(IAppointmentStore appointments, ICurrentUser currentUser)
{
    public async Task<AppointmentDetails> HandleAsync(Guid appointmentId, CancellationToken cancellationToken)
    {
        // BR-19, A14: a pet owner gets 404 for an appointment that is not of one of their pets that is not deleted.
        var mayRead = currentUser.OnlyOwnerId() is not { } ownerId
            || await appointments.IsOfOwnerAsync(appointmentId, ownerId, cancellationToken);
        var appointment = mayRead ? await appointments.FindDetailsAsync(appointmentId, cancellationToken) : null;

        return appointment ?? throw new NotFoundException("The appointment does not exist.");
    }
}
