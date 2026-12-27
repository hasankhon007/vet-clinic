namespace VetClinic.WebApi.Endpoints;

/// <summary>An appointment in the list. The medical texts are only in <see cref="AppointmentResponse"/>.</summary>
/// <param name="Weight">Of the pet, in kilograms.</param>
/// <param name="CanBeRescheduled">Whether the current user may reschedule it now (BR-5).</param>
/// <param name="CanEditMedicalRecord">Whether the current user may change the medical fields now (BR-6).</param>
/// <param name="AvailableTransitions">What the current user may ask for next. Asking can still fail on a data guard, such as a missing diagnosis.</param>
public sealed record AppointmentListItemResponse(
    Guid Id,
    Guid PetId,
    string PetName,
    Guid VeterinarianId,
    string VeterinarianName,
    Guid AdministratorId,
    string AdministratorName,
    DateTimeOffset StartTime,
    int DurationMinutes,
    DateTimeOffset EndTime,
    string Complaint,
    decimal? Weight,
    string Status,
    bool CanBeRescheduled,
    bool CanEditMedicalRecord,
    IReadOnlyList<AvailableTransitionResponse> AvailableTransitions);
