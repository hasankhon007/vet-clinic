using System.Globalization;
using VetClinic.Application.Audit;
using VetClinic.Application.Auth;
using VetClinic.Application.Errors;
using VetClinic.Domain.Appointments;
using VetClinic.Domain.Audit;

namespace VetClinic.Application.Appointments;

/// <summary>What the commands on line items have in common.</summary>
internal static class LineItemChange
{
    /// <summary>The appointment, locked, if the current user may change its line items now (BR-6).</summary>
    public static async Task<(Appointment Appointment, TransitionActor Actor)> LockAsync(
        IAppointmentStore appointments, ICurrentUser currentUser, Guid appointmentId, CancellationToken cancellationToken)
    {
        var appointment = await appointments.LockAsync(appointmentId, cancellationToken)
            ?? throw new NotFoundException("The appointment does not exist.");
        var actor = new TransitionActor(currentUser.Role, currentUser.EmployeeId);
        MedicalRecordRefusal.ThrowIfRefused(appointment.CheckMedicalRecordAccess(actor), "Services and medications");
        return (appointment, actor);
    }

    /// <summary>The message for a quantity that is not allowed, or null.</summary>
    public static string? QuantityError(decimal? quantity) => quantity switch
    {
        { } value when Quantity.IsValid(value) => null,
        null or <= 0 => "Enter a quantity above zero, such as 1.5.",
        > Quantity.MaxValue => "Quantity is too large.",
        _ => $"Quantity can have at most {Quantity.DecimalPlaces} decimal places.",
    };

    /// <summary>How the audit log shows an item. It names the item, so that a removed one can still be told.</summary>
    public static string Describe(string name, decimal quantity, decimal unitPrice) =>
        string.Create(CultureInfo.InvariantCulture, $"{name}: {quantity:0.##} x {unitPrice:0.00}");

    /// <summary>Records a change (BR-2). The entry is stored by the save of the change.</summary>
    public static void Record(
        IAuditLog auditLog,
        ICurrentUser currentUser,
        TimeProvider clock,
        Guid appointmentId,
        AuditAction action,
        string? oldValue,
        string? newValue) =>
        auditLog.Add(new AuditEntry(
            appointmentId, currentUser.UserId, clock.GetUtcNow(), action, oldValue, newValue));
}
