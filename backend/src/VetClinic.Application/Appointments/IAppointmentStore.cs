using VetClinic.Application.Pets;
using VetClinic.Domain.Appointments;

namespace VetClinic.Application.Appointments;

/// <summary>Reads and stores appointments. Implemented in Infrastructure.</summary>
public interface IAppointmentStore
{
    Task<AppointmentDetails?> FindDetailsAsync(Guid appointmentId, CancellationToken cancellationToken);

    /// <summary>One page of the matching appointments, ordered by start, and the number of all of them.</summary>
    Task<AppointmentPage> ListAsync(
        AppointmentFilter filter, int page, int pageSize, CancellationToken cancellationToken);

    /// <summary>Whether the appointment is one of a pet of this owner that is not deleted.</summary>
    Task<bool> IsOfOwnerAsync(Guid appointmentId, Guid ownerId, CancellationToken cancellationToken);

    /// <summary>The history on the card of this pet. Empty lists when the pet has no appointments.</summary>
    Task<PetHistory> GetPetHistoryAsync(Guid petId, CancellationToken cancellationToken);

    /// <summary>Whether any of these pets has an appointment that is not in a terminal status (BR-16).</summary>
    Task<bool> AnyOpenAsync(Guid[] petIds, CancellationToken cancellationToken);

    /// <summary>Whether this veterinarian has an appointment that is not in a terminal status (BR-20).</summary>
    Task<bool> AnyOpenOfVeterinarianAsync(Guid veterinarianId, CancellationToken cancellationToken);

    /// <summary>
    /// The appointment to change, with its row locked until the transaction ends. Every command that changes an
    /// appointment calls this first, inside <see cref="Transactions.ITransactionRunner"/>.
    /// <see cref="SaveChangesAsync"/> stores the changes.
    /// </summary>
    Task<Appointment?> LockAsync(Guid appointmentId, CancellationToken cancellationToken);

    /// <summary>
    /// The stored data that the transition guards need. The only place that collects it. The appointment comes from
    /// <see cref="LockAsync"/>, so that nothing it counts can change before the transaction ends.
    /// </summary>
    Task<TransitionFacts> GetTransitionFactsAsync(Appointment appointment, CancellationToken cancellationToken);

    /// <summary>
    /// The item to change or remove, or null when this appointment has no such item. The appointment comes from
    /// <see cref="LockAsync"/>.
    /// </summary>
    Task<LineItem?> FindLineItemAsync(Guid appointmentId, Guid lineItemId, CancellationToken cancellationToken);

    /// <summary>All items of the appointment, which comes from <see cref="LockAsync"/>.</summary>
    Task<IReadOnlyList<LineItem>> ListLineItemsAsync(Guid appointmentId, CancellationToken cancellationToken);

    /// <summary>The sum of the payments of the appointment, which comes from <see cref="LockAsync"/>.</summary>
    Task<decimal> GetAmountPaidAsync(Guid appointmentId, CancellationToken cancellationToken);

    /// <summary><see cref="SaveChangesAsync"/> stores the payment.</summary>
    void AddPayment(Payment payment);

    /// <summary><see cref="SaveChangesAsync"/> stores the item.</summary>
    void AddLineItem(LineItem item);

    /// <summary><see cref="SaveChangesAsync"/> removes the item.</summary>
    void RemoveLineItem(LineItem item);

    /// <summary>
    /// The prescription to change or remove, or null when this appointment has no such prescription. The appointment
    /// comes from <see cref="LockAsync"/>.
    /// </summary>
    Task<Prescription?> FindPrescriptionAsync(
        Guid appointmentId, Guid prescriptionId, CancellationToken cancellationToken);

    /// <summary><see cref="SaveChangesAsync"/> stores the prescription.</summary>
    void AddPrescription(Prescription prescription);

    /// <summary><see cref="SaveChangesAsync"/> removes the prescription.</summary>
    void RemovePrescription(Prescription prescription);

    /// <exception cref="Errors.ConflictException">The veterinarian has another appointment at this time (BR-4).</exception>
    Task AddAsync(Appointment appointment, CancellationToken cancellationToken);

    /// <exception cref="Errors.ConflictException">The veterinarian has another appointment at this time (BR-4).</exception>
    Task SaveChangesAsync(CancellationToken cancellationToken);
}
