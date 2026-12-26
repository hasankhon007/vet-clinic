namespace VetClinic.WebApi.Endpoints;

/// <param name="AvailableTransitions">What the current user may ask for next. Asking can still fail on a data guard, such as a missing diagnosis.</param>
public sealed record AppointmentResponse(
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
    string Status,
    bool CanBeRescheduled,
    IReadOnlyList<AvailableTransitionResponse> AvailableTransitions);
