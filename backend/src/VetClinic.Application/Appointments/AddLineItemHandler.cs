using VetClinic.Application.Audit;
using VetClinic.Application.Auth;
using VetClinic.Application.Catalog;
using VetClinic.Application.Errors;
using VetClinic.Application.Transactions;
using VetClinic.Domain.Appointments;
using VetClinic.Domain.Audit;

namespace VetClinic.Application.Appointments;

/// <summary>Adds a service or a medication to an appointment in progress and records it (BR-2, BR-6).</summary>
public sealed class AddLineItemHandler(
    IAppointmentStore appointments,
    IServiceStore services,
    IMedicationStore medications,
    IAuditLog auditLog,
    ITransactionRunner transactions,
    ICurrentUser currentUser,
    TimeProvider clock)
{
    public async Task<AppointmentDetails> HandleAsync(
        Guid appointmentId, LineItemFields input, CancellationToken cancellationToken)
    {
        await transactions.RunAsync(() => AddAsync(appointmentId, input, cancellationToken), cancellationToken);

        return await appointments.FindDetailsAsync(appointmentId, cancellationToken)
            ?? throw new NotFoundException("The appointment does not exist.");
    }

    private async Task AddAsync(Guid appointmentId, LineItemFields input, CancellationToken cancellationToken)
    {
        var (appointment, actor) = await LineItemChange.LockAsync(
            appointments, currentUser, appointmentId, cancellationToken);
        var quantity = CheckInput(input);
        var item = input.ServiceId is { } serviceId
            ? await ForServiceAsync(appointment, actor, serviceId, quantity, cancellationToken)
            : await ForMedicationAsync(appointment, actor, input.MedicationId!.Value, quantity, cancellationToken);

        appointments.AddLineItem(item);
        LineItemChange.Record(
            auditLog,
            currentUser,
            clock,
            appointment.Id,
            AuditAction.LineItemAdded,
            oldValue: null,
            newValue: LineItemChange.Describe(item.Name, item.Quantity, item.UnitPrice));
        await appointments.SaveChangesAsync(cancellationToken);
    }

    private static decimal CheckInput(LineItemFields input)
    {
        var errors = new Dictionary<string, string[]>();
        if (input.ServiceId is null == input.MedicationId is null)
        {
            errors["serviceId"] = ["Choose either a service or a medication."];
        }

        if (LineItemChange.QuantityError(input.Quantity) is { } error)
        {
            errors["quantity"] = [error];
        }

        return errors.Count == 0 ? input.Quantity!.Value : throw new ValidationException(errors);
    }

    private async Task<LineItem> ForServiceAsync(
        Appointment appointment,
        TransitionActor actor,
        Guid serviceId,
        decimal quantity,
        CancellationToken cancellationToken)
    {
        var service = await services.FindAsync(serviceId, cancellationToken)
            ?? throw Unknown("serviceId", "Choose an existing service.");
        // BR-17
        return service.IsActive
            ? appointment.AddLineItem(actor, service, quantity)
            : throw new ConflictException("The service is deactivated and cannot be added.");
    }

    private async Task<LineItem> ForMedicationAsync(
        Appointment appointment,
        TransitionActor actor,
        Guid medicationId,
        decimal quantity,
        CancellationToken cancellationToken)
    {
        var medication = await medications.FindAsync(medicationId, cancellationToken)
            ?? throw Unknown("medicationId", "Choose an existing medication.");
        // BR-17
        return medication.IsActive
            ? appointment.AddLineItem(actor, medication, quantity)
            : throw new ConflictException("The medication is deactivated and cannot be added.");
    }

    private static ValidationException Unknown(string field, string message) =>
        new(new Dictionary<string, string[]> { [field] = [message] });
}
