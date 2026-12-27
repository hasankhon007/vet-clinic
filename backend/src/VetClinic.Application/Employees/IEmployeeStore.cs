using VetClinic.Domain.Users;

namespace VetClinic.Application.Employees;

/// <summary>Reads and stores employees and their accounts. Implemented in Infrastructure.</summary>
public interface IEmployeeStore
{
    Task<IReadOnlyList<EmployeeDetails>> ListAsync(CancellationToken cancellationToken);

    Task<EmployeeDetails?> FindDetailsAsync(Guid employeeId, CancellationToken cancellationToken);

    Task<IReadOnlyList<VeterinarianSummary>> ListVeterinariansAsync(CancellationToken cancellationToken);

    /// <summary>The employee to change. <see cref="SaveChangesAsync"/> stores the changes.</summary>
    Task<Employee?> FindAsync(Guid employeeId, CancellationToken cancellationToken);

    /// <summary>
    /// The employees with these IDs, with their rows locked until the transaction ends. Unknown IDs are left out.
    /// To be called inside <see cref="Transactions.ITransactionRunner"/>.
    /// </summary>
    Task<IReadOnlyList<Employee>> LockAsync(Guid[] employeeIds, CancellationToken cancellationToken);

    /// <summary>
    /// All active administrators, with their rows locked until the transaction ends. To be called inside
    /// <see cref="Transactions.ITransactionRunner"/>.
    /// </summary>
    Task<IReadOnlyList<Employee>> LockActiveAdministratorsAsync(CancellationToken cancellationToken);

    /// <param name="email">The address in its stored form.</param>
    Task<bool> IsEmailInUseAsync(string email, CancellationToken cancellationToken);

    /// <summary>Stores a new account and its employee record together.</summary>
    /// <exception cref="Errors.ConflictException">The email is already used by another account.</exception>
    Task AddAsync(User user, Employee employee, CancellationToken cancellationToken);

    Task SaveChangesAsync(CancellationToken cancellationToken);
}
