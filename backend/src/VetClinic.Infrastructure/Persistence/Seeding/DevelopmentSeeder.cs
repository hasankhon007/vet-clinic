using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using VetClinic.Application.Auth;
using VetClinic.Domain.Users;

namespace VetClinic.Infrastructure.Persistence.Seeding;

/// <summary>Creates the development accounts that are missing. Existing accounts are not changed.</summary>
internal sealed class DevelopmentSeeder(AppDbContext dbContext, IPasswordHashing passwords, IConfiguration configuration)
{
    private const int MinimumPasswordLength = 8;

    public async Task SeedAsync(CancellationToken cancellationToken)
    {
        var password = configuration["Seed:Password"];
        if (string.IsNullOrWhiteSpace(password) || password.Length < MinimumPasswordLength)
        {
            throw new InvalidOperationException(
                $"The password of the seeded accounts is missing or too short. Set the Seed__Password environment variable to at least {MinimumPasswordLength} characters (see .env.example).");
        }

        if (await CreateUserAsync(DevelopmentAccounts.AdministratorEmail, Role.Administrator) is { } administrator)
        {
            dbContext.Employees.Add(new Employee("Seeded Administrator", administrator));
        }

        if (await CreateUserAsync(DevelopmentAccounts.VeterinarianEmail, Role.Veterinarian) is { } veterinarian)
        {
            dbContext.Employees.Add(new Employee("Seeded Veterinarian", veterinarian, "General practice"));
        }

        await CreateUserAsync(DevelopmentAccounts.PetOwnerEmail, Role.PetOwner);

        await dbContext.SaveChangesAsync(cancellationToken);

        async Task<User?> CreateUserAsync(string email, Role role)
        {
            if (await dbContext.Users.AnyAsync(user => user.Email == email, cancellationToken))
            {
                return null;
            }

            var user = new User(email, passwords.Hash(password), role);
            dbContext.Users.Add(user);
            return user;
        }
    }
}
