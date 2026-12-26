using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using VetClinic.Domain.Users;
using VetClinic.Infrastructure.Persistence;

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
        await using var factory = api.Factory.WithWebHostBuilder(builder => builder
            .UseSetting("ConnectionStrings:Database", connectionString));
        using (factory.CreateClient())
        {
        }

        await using var scope = factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await dbContext.Owners.ExecuteDeleteAsync(cancellationToken);

        await using var restarted = api.Factory.WithWebHostBuilder(builder => builder
            .UseSetting("ConnectionStrings:Database", connectionString));
        using var client = restarted.CreateClient();

        var owner = await dbContext.Owners.AsNoTracking().SingleAsync(cancellationToken);
        var account = await dbContext.Users.SingleAsync(user => user.Role == Role.PetOwner, cancellationToken);
        Assert.Equal(account.Id, owner.UserId);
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
