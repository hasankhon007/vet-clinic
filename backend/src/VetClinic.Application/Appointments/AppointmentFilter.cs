using VetClinic.Domain.Appointments;

namespace VetClinic.Application.Appointments;

/// <summary>The checked filters of the list. A null one does not narrow it.</summary>
/// <param name="StartsFrom">The earliest start that matches.</param>
/// <param name="StartsBefore">The first start after the matching ones.</param>
/// <param name="OwnerId">Only appointments of this owner's pets that are not deleted (A14).</param>
public sealed record AppointmentFilter(
    AppointmentStatus? Status,
    DateTimeOffset? StartsFrom,
    DateTimeOffset? StartsBefore,
    Guid? VeterinarianId,
    Guid? PetId,
    Guid? OwnerId);
