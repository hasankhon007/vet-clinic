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
        IQueryable<Pet> pets = dbContext.Pets;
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

    public Task<Pet?> FindAsync(Guid petId, CancellationToken cancellationToken) =>
        dbContext.Pets.SingleOrDefaultAsync(pet => pet.Id == petId, cancellationToken);

    public Task<bool> OwnerExistsAsync(Guid ownerId, CancellationToken cancellationToken) =>
        dbContext.Owners.AnyAsync(owner => owner.Id == ownerId, cancellationToken);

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
            pet.ChipNumber);
}
