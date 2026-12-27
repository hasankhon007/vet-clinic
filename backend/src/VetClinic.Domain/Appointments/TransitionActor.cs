using VetClinic.Domain.Users;

namespace VetClinic.Domain.Appointments;

/// <summary>The user who asks for a transition or a change of the medical record. A pet owner has no employee ID.</summary>
public sealed record TransitionActor(Role Role, Guid? EmployeeId);
