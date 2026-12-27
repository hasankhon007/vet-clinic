using Microsoft.EntityFrameworkCore;
using VetClinic.Application.Auth;
using VetClinic.Domain.Users;

namespace VetClinic.Infrastructure.Persistence;

internal sealed class UserAccounts(AppDbContext dbContext) : IUserAccounts
{
    public Task<UserAccount?> FindByEmailAsync(string email, CancellationToken cancellationToken) =>
        FindAsync(dbContext.Users.Where(user => user.Email == email), cancellationToken);

    public Task<UserAccount?> FindByIdAsync(Guid userId, CancellationToken cancellationToken) =>
        FindAsync(dbContext.Users.Where(user => user.Id == userId), cancellationToken);

    private Task<UserAccount?> FindAsync(IQueryable<User> users, CancellationToken cancellationToken) =>
        (from user in users.AsNoTracking()
         join employee in dbContext.Employees on user.Id equals employee.UserId into employees
         from employee in employees.DefaultIfEmpty()
         join owner in dbContext.Owners on (Guid?)user.Id equals owner.UserId into owners
         from owner in owners.DefaultIfEmpty()
         select new UserAccount(
             user.Id,
             user.Email,
             user.PasswordHash,
             user.Role,
             employee == null ? null : employee.Id,
             employee != null && employee.IsActive,
             owner == null ? null : owner.Id,
             owner != null && owner.DeletedAt != null))
        .SingleOrDefaultAsync(cancellationToken);
}
