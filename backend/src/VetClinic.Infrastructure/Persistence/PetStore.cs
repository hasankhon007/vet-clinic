using Microsoft.EntityFrameworkCore;
using Npgsql;
using VetClinic.Application.Errors;
using VetClinic.Application.Pets;
using VetClinic.Domain.Pets;
using VetClinic.Infrastructure.Persistence.Configurations;

namespace VetClinic.Infrastructure.Persistence;

internal sealed class PetStore(AppDbContext dbContext) : IPetStore
{
    public async Task<IReadOnlyList<PetDetails>> SearchAsync(
        string? text, string? chipNumber, Guid? ownerId, CancellationToken cancellationToken)
    {
        var pets = dbContext.Pets.Where(pet => pet.DeletedAt == null);
        if (ownerId is not null)
        {
            pets = pets.Where(pet => pet.OwnerId == ownerId);
        }

        if (text is not null)
        {
            var pattern = LikePattern.Containing(text);
            pets = pets.Where(pet =>
                EF.Functions.ILike(pet.Name, pattern, LikePattern.Escape)
                || (chipNumber != null && pet.ChipNumber == chipNumber));
        }

        return await Details(pets).ToListAsync(cancellationToken);
    }

    public Task<PetDetails?> FindDetailsAsync(Guid petId, CancellationToken cancellationToken) =>
        Details(dbContext.Pets.Where(pet => pet.Id == petId)).SingleOrDefaultAsync(cancellationToken);

    // The lock queries are not composed further, so that PostgreSQL gets the lock clause at their end.
    public async Task<Pet?> LockAsync(Guid petId, CancellationToken cancellationToken) =>
        (await dbContext.Pets
            .FromSql($"""SELECT * FROM "Pets" WHERE "Id" = {petId} FOR UPDATE""")
            .ToListAsync(cancellationToken))
        .SingleOrDefault();

    // Ordered, so that two requests that lock the same pets do not wait for each other.
    public async Task<IReadOnlyList<Pet>> LockActiveOfOwnerAsync(Guid ownerId, CancellationToken cancellationToken) =>
        await dbContext.Pets
            .FromSql($"""SELECT * FROM "Pets" WHERE "OwnerId" = {ownerId} AND "DeletedAt" IS NULL ORDER BY "Id" FOR UPDATE""")
            .ToListAsync(cancellationToken);

    public Task<bool> IsChipNumberInUseAsync(string chipNumber, Guid? exceptPetId, CancellationToken cancellationToken) =>
        dbContext.Pets.AnyAsync(
            pet => pet.ChipNumber == chipNumber && pet.DeletedAt == null && pet.Id != exceptPetId,
            cancellationToken);

    public Task AddAsync(Pet pet, CancellationToken cancellationToken)
    {
        dbContext.Pets.Add(pet);
        return SaveChangesAsync(cancellationToken);
    }

    // The check before saving can be passed by two requests at once, so the database has the last word.
    public async Task SaveChangesAsync(CancellationToken cancellationToken)
    {
        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation,
            ConstraintName: PetConfiguration.UniqueActiveChipNumberIndex,
        })
        {
            throw new ConflictException("This chip number belongs to another pet.");
        }
    }

    // Ordered here, because a join does not keep an order set before it.
    private IQueryable<PetDetails> Details(IQueryable<Pet> pets) =>
        from pet in pets.AsNoTracking()
        join owner in dbContext.Owners on pet.OwnerId equals owner.Id
        orderby pet.Name, pet.Id
        select new PetDetails(
            pet.Id,
            pet.OwnerId,
            owner.FullName,
            pet.Name,
            pet.Species,
            pet.Breed,
            pet.Sex,
            pet.DateOfBirth,
            pet.Coloring,
            pet.ChipNumber,
            pet.DeletedAt != null);
}
