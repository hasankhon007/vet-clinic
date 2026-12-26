using VetClinic.Domain.Users;

namespace VetClinic.Application.Auth;

public sealed record CurrentUserDetails(Guid Id, string Email, Role Role, Guid? EmployeeId);
