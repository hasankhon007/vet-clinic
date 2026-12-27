namespace VetClinic.WebApi.Endpoints;

/// <param name="Date">When it was recorded.</param>
/// <param name="RecordedById">Employee ID of the administrator who recorded it.</param>
public sealed record PaymentResponse(
    Guid Id, decimal Amount, DateTimeOffset Date, Guid RecordedById, string RecordedByName);
