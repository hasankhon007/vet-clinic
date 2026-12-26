namespace VetClinic.Domain.Appointments;

/// <summary>Whether a user may change the medical record (BR-6). The refusals are in the order in which they are checked.</summary>
public enum MedicalRecordAccess
{
    /// <summary>The user is not the assigned veterinarian.</summary>
    NotAssigned,

    /// <summary>The user is the assigned veterinarian, but the appointment is not in progress.</summary>
    NotInProgress,

    Allowed,
}
