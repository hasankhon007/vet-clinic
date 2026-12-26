using VetClinic.Domain.Appointments;

namespace VetClinic.Application.Appointments;

internal static class StatusName
{
    /// <summary>
    /// The status with exactly this name, or null. Enum.TryParse would also take numbers and lists of names.
    /// </summary>
    public static AppointmentStatus? Find(string? name)
    {
        foreach (var status in Enum.GetValues<AppointmentStatus>())
        {
            if (status.ToString() == name)
            {
                return status;
            }
        }

        return null;
    }
}
