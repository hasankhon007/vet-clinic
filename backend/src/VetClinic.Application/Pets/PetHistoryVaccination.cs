namespace VetClinic.Application.Pets;

/// <summary>A line item whose service is in the vaccination category (BR-7).</summary>
/// <param name="StartTime">Start of the appointment of the item.</param>
/// <param name="Name">The name the item was added with (BR-9).</param>
public sealed record PetHistoryVaccination(
    Guid LineItemId, Guid AppointmentId, DateTimeOffset StartTime, string Name, decimal Quantity);
