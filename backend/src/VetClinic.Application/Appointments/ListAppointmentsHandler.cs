using System.Globalization;
using VetClinic.Application.Errors;
using VetClinic.Domain.Appointments;
using VetClinic.Domain.Clinic;

namespace VetClinic.Application.Appointments;

/// <summary>One page of the appointments table, filtered and ordered by start time (AC-11).</summary>
public sealed class ListAppointmentsHandler(IAppointmentStore appointments, ClinicTimeZone clinic)
{
    public const int DefaultPageSize = 20;

    public const int MaxPageSize = 100;

    public Task<AppointmentPage> HandleAsync(AppointmentQuery query, CancellationToken cancellationToken)
    {
        var errors = new Dictionary<string, string[]>();
        var status = ReadStatus(query.Status, errors);
        var from = ReadDate(query.From, "from", errors);
        var to = ReadDate(query.To, "to", errors);
        if (from > to)
        {
            errors["to"] = ["The last date cannot be before the first one."];
        }

        var page = query.Page ?? 1;
        if (page < 1)
        {
            errors["page"] = ["The page starts at 1."];
        }

        var pageSize = query.PageSize ?? DefaultPageSize;
        if (pageSize is < 1 or > MaxPageSize)
        {
            errors["pageSize"] = [$"The page size is from 1 to {MaxPageSize}."];
        }

        if (errors.Count > 0)
        {
            throw new ValidationException(errors);
        }

        // A16: both dates are included, so the range ends where the day after the last one starts.
        var filter = new AppointmentFilter(
            status,
            from is { } first ? clinic.StartOfDay(first) : null,
            to is { } last && last < DateOnly.MaxValue ? clinic.StartOfDay(last.AddDays(1)) : null,
            query.VeterinarianId,
            query.PetId);

        return appointments.ListAsync(filter, page, pageSize, cancellationToken);
    }

    // Only the names are accepted: Enum.TryParse would also take numbers and lists of names.
    private static AppointmentStatus? ReadStatus(string? value, Dictionary<string, string[]> errors)
    {
        if (string.IsNullOrEmpty(value))
        {
            return null;
        }

        foreach (var status in Enum.GetValues<AppointmentStatus>())
        {
            if (status.ToString() == value)
            {
                return status;
            }
        }

        errors["status"] = ["Choose an existing status."];
        return null;
    }

    private static DateOnly? ReadDate(string? value, string field, Dictionary<string, string[]> errors)
    {
        if (string.IsNullOrEmpty(value))
        {
            return null;
        }

        if (DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
        {
            return date;
        }

        errors[field] = ["Enter the date as yyyy-MM-dd."];
        return null;
    }
}
