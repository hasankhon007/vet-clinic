using VetClinic.Domain.Appointments;

namespace VetClinic.Application.Appointments;

/// <summary>Reads and stores appointments. Implemented in Infrastructure.</summary>
public interface IAppointmentStore
{
    Task<AppointmentDetails?> FindDetailsAsync(Guid appointmentId, CancellationToken cancellationToken);

    /// <summary>One page of the matching appointments, ordered by start, and the number of all of them.</summary>
    Task<AppointmentPage> ListAsync(
        AppointmentFilter filter, int page, int pageSize, CancellationToken cancellationToken);

    /// <summary>
    /// The appointment to change, with its row locked until the transaction ends. Every command that changes an
    /// appointment calls this first, inside <see cref="Transactions.ITransactionRunner"/>.
    /// <see cref="SaveChangesAsync"/> stores the changes.
    /// </summary>
    Task<Appointment?> LockAsync(Guid appointmentId, CancellationToken cancellationToken);

    /// <exception cref="Errors.ConflictException">The veterinarian has another appointment at this time (BR-4).</exception>
    Task AddAsync(Appointment appointment, CancellationToken cancellationToken);

    /// <exception cref="Errors.ConflictException">The veterinarian has another appointment at this time (BR-4).</exception>
    Task SaveChangesAsync(CancellationToken cancellationToken);
}
