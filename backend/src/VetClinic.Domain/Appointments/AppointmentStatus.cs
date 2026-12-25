namespace VetClinic.Domain.Appointments;

/// <summary>The statuses of TASK.md section 5. <see cref="AppointmentStateMachine"/> decides how they follow each other.</summary>
public enum AppointmentStatus
{
    Scheduled,
    CheckedIn,
    InProgress,
    OnHold,
    Ready,
    Paid,
    Closed,
    Cancelled,
}
