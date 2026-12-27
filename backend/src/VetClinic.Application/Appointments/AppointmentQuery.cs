namespace VetClinic.Application.Appointments;

/// <summary>What a reader of the list asks for, not yet checked. A missing filter does not narrow the list.</summary>
/// <param name="From">First calendar date in the clinic time zone, as yyyy-MM-dd.</param>
/// <param name="To">Last calendar date, which is included.</param>
public sealed record AppointmentQuery(
    string? Status,
    string? From,
    string? To,
    Guid? VeterinarianId,
    Guid? PetId,
    int? Page,
    int? PageSize);
