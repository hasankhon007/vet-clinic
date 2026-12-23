using VetClinic.Domain.Users;

namespace VetClinic.Application.Employees;

/// <summary>Checks of the fields that both creating and updating an employee accept.</summary>
internal static class EmployeeInput
{
    public static void CheckFullName(string? fullName, Dictionary<string, string[]> errors)
    {
        if (string.IsNullOrWhiteSpace(fullName))
        {
            errors["fullName"] = ["Full name is required."];
        }
        else if (fullName.Trim().Length > Employee.MaxFullNameLength)
        {
            errors["fullName"] = [$"Full name can have at most {Employee.MaxFullNameLength} characters."];
        }
    }

    /// <param name="role">Null when the role of the request is itself invalid.</param>
    public static void CheckSpecialization(string? specialization, Role? role, Dictionary<string, string[]> errors)
    {
        if (string.IsNullOrWhiteSpace(specialization))
        {
            return;
        }

        if (role is { } known && !Employee.MayHaveSpecialization(known))
        {
            errors["specialization"] = ["Only a veterinarian has a specialization."];
        }
        else if (specialization.Trim().Length > Employee.MaxSpecializationLength)
        {
            errors["specialization"] = [$"Specialization can have at most {Employee.MaxSpecializationLength} characters."];
        }
    }
}
