namespace VetClinic.WebApi.Endpoints;

public sealed record CurrentUserResponse(Guid Id, string Email, string Role, Guid? EmployeeId);
