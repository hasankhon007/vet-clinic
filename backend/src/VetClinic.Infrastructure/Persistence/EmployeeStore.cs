using Microsoft.EntityFrameworkCore;
using Npgsql;
using VetClinic.Application.Employees;
using VetClinic.Application.Errors;
using VetClinic.Domain.Users;

namespace VetClinic.Infrastructure.Persistence;

internal sealed class EmployeeStore(AppDbContext dbContext) : IEmployeeStore
{
    private const string UniqueEmailIndex = "IX_Users_Email";

    public async Task<IReadOnlyList<EmployeeDetails>> ListAsync(CancellationToken cancellationToken) =>
        await Details(dbContext.Employees.OrderBy(employee => employee.FullName).ThenBy(employee => employee.Id))
            .ToListAsync(cancellationToken);

    public Task<EmployeeDetails?> FindDetailsAsync(Guid employeeId, CancellationToken cancellationToken) =>
        Details(dbContext.Employees.Where(employee => employee.Id == employeeId))
            .SingleOrDefaultAsync(cancellationToken);

    public async Task<IReadOnlyList<VeterinarianSummary>> ListVeterinariansAsync(CancellationToken cancellationToken) =>
        await dbContext.Employees
            .AsNoTracking()
            .Where(employee => employee.Role == Role.Veterinarian)
            .OrderBy(employee => employee.FullName)
            .ThenBy(employee => employee.Id)
            .Select(employee => new VeterinarianSummary(employee.Id, employee.FullName, employee.IsActive))
            .ToListAsync(cancellationToken);

    public Task<Employee?> FindAsync(Guid employeeId, CancellationToken cancellationToken) =>
        dbContext.Employees.SingleOrDefaultAsync(employee => employee.Id == employeeId, cancellationToken);

    // Ordered, so that two requests that lock the same employees do not wait for each other.
    public async Task<IReadOnlyList<Employee>> LockAsync(Guid[] employeeIds, CancellationToken cancellationToken) =>
        await dbContext.Employees
            .FromSql($"""SELECT * FROM "Employees" WHERE "Id" = ANY ({employeeIds}) ORDER BY "Id" FOR UPDATE""")
            .ToListAsync(cancellationToken);

    // Ordered like LockAsync. After waiting for a lock, PostgreSQL checks the row again, so an administrator who was
    // deactivated meanwhile is left out.
    public async Task<IReadOnlyList<Employee>> LockActiveAdministratorsAsync(CancellationToken cancellationToken) =>
        await dbContext.Employees
            .FromSql($"""
                SELECT * FROM "Employees" WHERE "Role" = {nameof(Role.Administrator)} AND "IsActive"
                ORDER BY "Id" FOR UPDATE
                """)
            .ToListAsync(cancellationToken);

    public Task<bool> IsEmailInUseAsync(string email, CancellationToken cancellationToken) =>
        dbContext.Users.AnyAsync(user => user.Email == email, cancellationToken);

    public async Task AddAsync(User user, Employee employee, CancellationToken cancellationToken)
    {
        dbContext.Users.Add(user);
        dbContext.Employees.Add(employee);

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation,
            ConstraintName: UniqueEmailIndex,
        })
        {
            // Another request took the email after it was checked.
            throw new ConflictException("This email is already used by another account.");
        }
    }

    public Task SaveChangesAsync(CancellationToken cancellationToken) => dbContext.SaveChangesAsync(cancellationToken);

    private IQueryable<EmployeeDetails> Details(IQueryable<Employee> employees) =>
        from employee in employees.AsNoTracking()
        join user in dbContext.Users on employee.UserId equals user.Id
        select new EmployeeDetails(
            employee.Id,
            employee.FullName,
            employee.Role,
            employee.Specialization,
            user.Email,
            employee.IsActive);
}
