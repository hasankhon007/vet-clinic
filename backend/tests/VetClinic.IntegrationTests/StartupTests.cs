using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using VetClinic.Domain.Audit;
using VetClinic.Domain.Users;
using VetClinic.Infrastructure.Persistence;
using VetClinic.Infrastructure.Persistence.Seeding;

namespace VetClinic.IntegrationTests;

public class StartupTests(ApiFixture api)
{
    [Fact]
    public async Task Starting_again_does_not_duplicate_or_change_the_seeded_accounts()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var before = await SeededAccountsAsync(cancellationToken);

        // A second start on the same database, with a different seed password.
        await using var factory = api.Factory.WithWebHostBuilder(builder => builder
            .UseSetting("Seed:Password", "another-password-for-this-start"));
        using var client = factory.CreateClient();

        var after = await SeededAccountsAsync(cancellationToken);
        Assert.Equal(3, after.Users.Count);
        Assert.Equal(2, after.Employees);
        Assert.Equal(before.Users, after.Users);
        Assert.Equal(1, await SeededOwnersAsync(cancellationToken));
    }

    // A database from before owners existed has the account without the owner record.
    [Fact]
    public async Task Starting_adds_the_owner_record_that_the_seeded_pet_owner_lacks()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        // A database of its own, so that other tests never see the seeded owner missing.
        var connectionString = new NpgsqlConnectionStringBuilder(api.ConnectionString)
        {
            Database = $"seed_{Guid.NewGuid():N}",
        }.ConnectionString;
        // The database of that time: the schema and the account, and nothing that the owner record would have.
        var options = new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(connectionString).Options;
        await using var dbContext = new AppDbContext(options);
        await dbContext.Database.MigrateAsync(cancellationToken);
        var account = new User(ApiFixture.SeededEmail(Role.PetOwner), "old-hash", Role.PetOwner);
        dbContext.Users.Add(account);
        await dbContext.SaveChangesAsync(cancellationToken);

        await using var factory = api.Factory.WithWebHostBuilder(builder => builder
            .UseSetting("ConnectionStrings:Database", connectionString));
        using var client = factory.CreateClient();

        var owner = await dbContext.Owners.AsNoTracking()
            .SingleAsync(record => record.UserId != null, cancellationToken);
        Assert.Equal(account.Id, owner.UserId);
        var pet = await dbContext.Pets.SingleAsync(record => record.OwnerId == owner.Id, cancellationToken);
        Assert.Equal(DevelopmentRecords.PetId, pet.Id);
    }

    [Fact]
    public async Task Starting_again_does_not_duplicate_the_seeded_records()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var before = await SeededRecordsAsync(cancellationToken);

        await using var factory = api.Factory.WithWebHostBuilder(builder => builder
            .UseSetting("Seed:Password", "another-password-for-this-start"));
        using var client = factory.CreateClient();

        // Owners, pets, appointments, line items, prescriptions, payments and audit entries of the seeded records.
        Assert.Equal([2, 2, 1, 1, 1, 1, 8], before);
        Assert.Equal(before, await SeededRecordsAsync(cancellationToken));
    }

    private async Task<int[]> SeededRecordsAsync(CancellationToken cancellationToken)
    {
        await using var scope = api.Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var pets = new[] { DevelopmentRecords.PetId, DevelopmentRecords.OtherPetId };
        var appointment = DevelopmentRecords.AppointmentId;
        var ownerIds = await dbContext.Pets.Where(pet => pets.Contains(pet.Id))
            .Select(pet => pet.OwnerId).ToListAsync(cancellationToken);

        return
        [
            await dbContext.Owners.CountAsync(owner => ownerIds.Contains(owner.Id), cancellationToken),
            await dbContext.Pets.CountAsync(pet => ownerIds.Contains(pet.OwnerId), cancellationToken),
            await dbContext.Appointments.CountAsync(record => pets.Contains(record.PetId), cancellationToken),
            await dbContext.LineItems.CountAsync(record => record.AppointmentId == appointment, cancellationToken),
            await dbContext.Prescriptions.CountAsync(record => record.AppointmentId == appointment, cancellationToken),
            await dbContext.Payments.CountAsync(record => record.AppointmentId == appointment, cancellationToken),
            await dbContext.Set<AuditEntry>()
                .CountAsync(record => record.AppointmentId == appointment, cancellationToken),
        ];
    }

    private async Task<int> SeededOwnersAsync(CancellationToken cancellationToken)
    {
        await using var scope = api.Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var email = ApiFixture.SeededEmail(Role.PetOwner);

        return await dbContext.Owners.CountAsync(
            owner => dbContext.Users.Any(user => user.Id == owner.UserId && user.Email == email), cancellationToken);
    }

    [Theory]
    [InlineData("Jwt:SigningKey", "", "Jwt__SigningKey")]
    [InlineData("Jwt:SigningKey", "too-short", "Jwt__SigningKey")]
    [InlineData("Seed:Password", "", "Seed__Password")]
    [InlineData("Seed:Password", "short", "Seed__Password")]
    public void Startup_with_a_missing_or_short_secret_fails_and_names_the_variable(
        string setting, string value, string variable)
    {
        using var factory = api.Factory.WithWebHostBuilder(builder => builder.UseSetting(setting, value));

        var exception = Assert.Throws<InvalidOperationException>(() => factory.CreateClient());

        Assert.Contains(variable, exception.Message);
    }

    private async Task<(List<(Guid Id, string PasswordHash)> Users, int Employees)> SeededAccountsAsync(
        CancellationToken cancellationToken)
    {
        await using var scope = api.Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var emails = Enum.GetValues<Role>().Select(ApiFixture.SeededEmail).ToList();

        var users = await dbContext.Users.Where(user => emails.Contains(user.Email)).OrderBy(user => user.Email)
            .Select(user => new { user.Id, user.PasswordHash }).ToListAsync(cancellationToken);
        var userIds = users.Select(user => user.Id).ToList();
        var employees = await dbContext.Employees.CountAsync(
            employee => userIds.Contains(employee.UserId), cancellationToken);

        return (users.Select(user => (user.Id, user.PasswordHash)).ToList(), employees);
    }
}
