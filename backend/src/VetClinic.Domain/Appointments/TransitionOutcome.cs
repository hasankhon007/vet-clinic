namespace VetClinic.Domain.Appointments;

/// <summary>The answer to a requested transition. The refusals are in the order in which they are checked.</summary>
public enum TransitionOutcome
{
    /// <summary>The transition is not in the table of TASK.md section 5.</summary>
    NotListed,

    /// <summary>The transition exists, but not for this user.</summary>
    Forbidden,

    /// <summary>The transition needs a reason, and none is given.</summary>
    ReasonRequired,

    /// <summary>The data of the appointment does not allow the transition yet.</summary>
    GuardFailed,

    Allowed,
}
