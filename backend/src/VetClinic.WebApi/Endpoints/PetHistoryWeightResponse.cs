namespace VetClinic.WebApi.Endpoints;

public sealed record PetHistoryWeightResponse(Guid AppointmentId, DateTimeOffset StartTime, decimal Weight);
