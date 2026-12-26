using System.Globalization;
using VetClinic.Domain.Appointments;
using VetClinic.Domain.Users;

namespace VetClinic.Application.Appointments;

/// <summary>Checks of the fields that both booking and rescheduling accept.</summary>
internal static class AppointmentInput
{
    // Every format has an offset: without one the time would depend on the time zone of the server.
    private static readonly string[] StartTimeFormats =
    [
        "yyyy-MM-dd'T'HH:mm'Z'",
        "yyyy-MM-dd'T'HH:mmzzz",
        "yyyy-MM-dd'T'HH:mm:ss.FFFFFFF'Z'",
        "yyyy-MM-dd'T'HH:mm:ss.FFFFFFFzzz",
    ];

    /// <summary>Adds a message for every invalid field.</summary>
    /// <param name="veterinarian">The employee that the input names, or null when there is none.</param>
    /// <param name="mayStartAt">Whether the appointment may start at this time.</param>
    /// <returns>The fields to store, or null when there is any error.</returns>
    public static CheckedAppointment? Check(
        AppointmentFields input,
        Employee? veterinarian,
        Func<DateTimeOffset, bool> mayStartAt,
        Dictionary<string, string[]> errors)
    {
        if (veterinarian?.Role != Role.Veterinarian)
        {
            errors["veterinarianId"] = ["Choose an existing veterinarian."];
        }

        if (!DateTimeOffset.TryParseExact(
                input.StartTime,
                StartTimeFormats,
                CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal,
                out var startTime))
        {
            errors["startTime"] = ["Enter the start date and time with a time zone offset."];
        }
        else if (!mayStartAt(startTime))
        {
            errors["startTime"] = ["The start cannot be in the past."];
        }

        if (input.DurationMinutes is not { } duration || !Appointment.IsValidDuration(startTime, duration))
        {
            errors["durationMinutes"] = ["Enter a valid duration in whole minutes, above zero."];
        }

        if (string.IsNullOrWhiteSpace(input.Complaint))
        {
            errors["complaint"] = ["Complaint is required."];
        }
        else if (input.Complaint.Trim().Length > Appointment.MaxComplaintLength)
        {
            errors["complaint"] = [$"Complaint can have at most {Appointment.MaxComplaintLength} characters."];
        }

        // No error means that the duration and the complaint are present.
        return errors.Count > 0
            ? null
            : new CheckedAppointment(startTime, input.DurationMinutes!.Value, input.Complaint!);
    }
}
