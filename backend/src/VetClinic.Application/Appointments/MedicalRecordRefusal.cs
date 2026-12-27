using VetClinic.Application.Errors;
using VetClinic.Domain.Appointments;

namespace VetClinic.Application.Appointments;

/// <summary>The errors for a change that BR-6 does not allow.</summary>
internal static class MedicalRecordRefusal
{
    /// <param name="subject">What was to be changed, as the start of a sentence.</param>
    public static void ThrowIfRefused(MedicalRecordAccess access, string subject)
    {
        switch (access)
        {
            case MedicalRecordAccess.Allowed:
                return;
            case MedicalRecordAccess.NotAssigned:
                throw new ForbiddenException(
                    $"Only the assigned veterinarian may change {char.ToLowerInvariant(subject[0])}{subject[1..]}.");
            case MedicalRecordAccess.NotInProgress:
                throw new ConflictException($"{subject} can be changed only while the appointment is in progress.");
            default:
                throw new InvalidOperationException($"Unknown medical record access {access}.");
        }
    }
}
