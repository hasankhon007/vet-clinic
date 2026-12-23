using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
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
