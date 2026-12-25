using VetClinic.Application.Errors;

namespace VetClinic.Application.Appointments;

public sealed class GetAppointmentHandler(IAppointmentStore appointments)
{
    public async Task<AppointmentDetails> HandleAsync(Guid appointmentId, CancellationToken cancellationToken) =>
        await appointments.FindDetailsAsync(appointmentId, cancellationToken)
            ?? throw new NotFoundException("The appointment does not exist.");
}
