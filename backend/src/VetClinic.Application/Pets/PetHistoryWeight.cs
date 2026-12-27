namespace VetClinic.Application.Pets;

/// <param name="StartTime">Start of the appointment at which the pet was weighed.</param>
/// <param name="Weight">In kilograms.</param>
public sealed record PetHistoryWeight(Guid AppointmentId, DateTimeOffset StartTime, decimal Weight);
