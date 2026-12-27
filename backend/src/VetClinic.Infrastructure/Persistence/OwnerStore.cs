using Microsoft.EntityFrameworkCore;
using Npgsql;
using VetClinic.Application.Errors;
using VetClinic.Application.Owners;
using VetClinic.Domain.Owners;
using VetClinic.Domain.Users;
using VetClinic.Infrastructure.Persistence.Configurations;

namespace VetClinic.Infrastructure.Persistence;

internal sealed class OwnerStore(AppDbContext dbContext) : IOwnerStore
{
    private const string UniqueEmailIndex = "IX_Users_Email";

    public async Task<IReadOnlyList<OwnerDetails>> SearchAsync(
        string? text, string? phone, Guid? onlyOwnerId, CancellationToken cancellationToken)
    {
        var owners = dbContext.Owners.Where(owner => owner.DeletedAt == null);
        if (onlyOwnerId is not null)
        {
            owners = owners.Where(owner => owner.Id == onlyOwnerId);
        }

        if (text is not null)
        {
            var pattern = LikePattern.Containing(text);
            owners = owners.Where(owner =>
                EF.Functions.ILike(owner.FullName, pattern, LikePattern.Escape) || (phone != null && owner.Phone == phone));
        }

        return await Details(owners.OrderBy(owner => owner.FullName).ThenBy(owner => owner.Id))
            .ToListAsync(cancellationToken);
    }

    public Task<OwnerDetails?> FindDetailsAsync(Guid ownerId, CancellationToken cancellationToken) =>
        Details(dbContext.Owners.Where(owner => owner.Id == ownerId)).SingleOrDefaultAsync(cancellationToken);

    // The query is not composed further, so that PostgreSQL gets the lock clause at its end.
    public async Task<Owner?> LockAsync(Guid ownerId, CancellationToken cancellationToken) =>
        (await dbContext.Owners
            .FromSql($"""SELECT * FROM "Owners" WHERE "Id" = {ownerId} FOR UPDATE""")
            .ToListAsync(cancellationToken))
        .SingleOrDefault();

    public Task<bool> IsPhoneInUseAsync(string phone, Guid? exceptOwnerId, CancellationToken cancellationToken) =>
        dbContext.Owners.AnyAsync(
            owner => owner.Phone == phone && owner.DeletedAt == null && owner.Id != exceptOwnerId,
            cancellationToken);

    public Task AddAsync(Owner owner, CancellationToken cancellationToken)
    {
        dbContext.Owners.Add(owner);
        return SaveChangesAsync(cancellationToken);
    }

    public Task AddLoginAsync(User user, CancellationToken cancellationToken)
    {
        dbContext.Users.Add(user);
        return SaveChangesAsync(cancellationToken);
    }

    // The checks before saving can be passed by two requests at once, so the database has the last word.
    public async Task SaveChangesAsync(CancellationToken cancellationToken)
    {
        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new ConflictException("The owner was changed by another request. Load it again.");
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation,
            ConstraintName: OwnerConfiguration.UniqueActivePhoneIndex,
        })
        {
            throw new ConflictException("This phone number belongs to another owner.");
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation,
            ConstraintName: UniqueEmailIndex,
        })
        {
            throw new ConflictException("This email is already used by another account.");
        }
    }

    private IQueryable<OwnerDetails> Details(IQueryable<Owner> owners) =>
        from owner in owners.AsNoTracking()
        join user in dbContext.Users on owner.UserId equals (Guid?)user.Id into users
        from user in users.DefaultIfEmpty()
        select new OwnerDetails(
            owner.Id,
            owner.FullName,
            owner.Phone,
            owner.Email,
            user == null ? null : user.Email,
            owner.DeletedAt != null);
}
