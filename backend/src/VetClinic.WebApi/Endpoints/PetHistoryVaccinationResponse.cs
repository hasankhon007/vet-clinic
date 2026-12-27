namespace VetClinic.WebApi.Endpoints;

public sealed record PetHistoryVaccinationResponse(
    Guid LineItemId, Guid AppointmentId, DateTimeOffset StartTime, string Name, decimal Quantity);
