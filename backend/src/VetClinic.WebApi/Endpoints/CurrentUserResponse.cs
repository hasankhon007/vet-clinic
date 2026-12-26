namespace VetClinic.WebApi.Endpoints;

/// <param name="TimeZone">IANA ID of the clinic time zone, in which the UI shows and reads times.</param>
public sealed record CurrentUserResponse(Guid Id, string Email, string Role, Guid? EmployeeId, string TimeZone);
