namespace VetClinic.Application.Appointments;

/// <summary>A payment as it is shown.</summary>
/// <param name="RecordedById">Employee ID of the administrator who recorded it.</param>
public sealed record PaymentDetails(
    Guid Id, decimal Amount, DateTimeOffset Date, Guid RecordedById, string RecordedByName);
