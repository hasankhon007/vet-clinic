using System.Net.Mail;
using VetClinic.Application.Auth;
using VetClinic.Application.Errors;
using VetClinic.Domain.Users;

namespace VetClinic.Application.Employees;

/// <summary>Creates an employee together with the account they sign in with (A1).</summary>
public sealed class CreateEmployeeHandler(IEmployeeStore employees, IPasswordHashing passwords)
{
    private const int MinimumPasswordLength = 8;

    public async Task<EmployeeDetails> HandleAsync(NewEmployee input, CancellationToken cancellationToken)
    {
        var errors = new Dictionary<string, string[]>();
        EmployeeInput.CheckFullName(input.FullName, errors);

        Role? role = input.Role switch
        {
            nameof(Role.Administrator) => Role.Administrator,
            nameof(Role.Veterinarian) => Role.Veterinarian,
            _ => null,
        };
        if (role is null)
        {
            errors["role"] = ["Role must be Administrator or Veterinarian."];
        }

        EmployeeInput.CheckSpecialization(input.Specialization, role, errors);

        var email = User.NormalizeEmail(input.Email ?? string.Empty);
        if (email.Length == 0)
        {
            errors["email"] = ["Email is required."];
        }
        else if (email.Length > User.MaxEmailLength || !IsEmailAddress(email))
        {
            errors["email"] = ["Enter a valid email address."];
        }

        if (string.IsNullOrWhiteSpace(input.Password) || input.Password.Length < MinimumPasswordLength)
        {
            errors["password"] = [$"Password must have at least {MinimumPasswordLength} characters."];
        }

        if (errors.Count > 0)
        {
            throw new ValidationException(errors);
        }

        if (await employees.IsEmailInUseAsync(email, cancellationToken))
        {
            throw new ConflictException("This email is already used by another account.");
        }

        // No error means that role, full name and password are present.
        var user = new User(email, passwords.Hash(input.Password!), role!.Value);
        var employee = new Employee(input.FullName!, user, input.Specialization);
        await employees.AddAsync(user, employee, cancellationToken);

        return new EmployeeDetails(
            employee.Id, employee.FullName, employee.Role, employee.Specialization, user.Email, employee.IsActive);
    }

    // MailAddress also accepts forms such as "Name <a@b>", so the whole text must be the address.
    private static bool IsEmailAddress(string email) =>
        MailAddress.TryCreate(email, out var parsed) && parsed.Address == email;
}
