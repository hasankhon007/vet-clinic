namespace VetClinic.Application.Appointments;

/// <param name="Page">Starts at 1.</param>
/// <param name="TotalCount">Appointments that match the filters, on all pages.</param>
public sealed record AppointmentPage(
    IReadOnlyList<AppointmentDetails> Items, int Page, int PageSize, int TotalCount);
