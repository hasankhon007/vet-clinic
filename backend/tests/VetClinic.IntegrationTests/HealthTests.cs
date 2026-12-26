using Microsoft.AspNetCore.Hosting;
using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using VetClinic.Infrastructure.Persistence;

namespace VetClinic.IntegrationTests;

public class HealthTests(ApiFixture api)
{
    [Fact]
    public async Task Health_with_a_migrated_database_returns_200_Healthy()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        using var client = api.CreateClient();

        var response = await client.GetAsync("/api/health", cancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Healthy", await response.Content.ReadAsStringAsync(cancellationToken));

        await using var scope = api.Factory.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<AppDbContext>().Database;
        Assert.Equal(
            new Npgsql.NpgsqlConnectionStringBuilder(api.ConnectionString).Port,
            new Npgsql.NpgsqlConnectionStringBuilder(database.GetConnectionString()).Port);
        Assert.NotEmpty(await database.GetAppliedMigrationsAsync(cancellationToken));
        Assert.Empty(await database.GetPendingMigrationsAsync(cancellationToken));
    }

    [Fact]
    public async Task Health_with_an_unreachable_database_returns_503_Unhealthy()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        // Production, so that startup does not try to migrate. Nothing listens on port 1.
        await using var factory = api.Factory.WithWebHostBuilder(builder => builder
            .UseEnvironment("Production")
            .UseSetting("ConnectionStrings:Database", "Host=127.0.0.1;Port=1;Database=none;Username=none;Timeout=2"));
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/api/health", cancellationToken);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal("Unhealthy", await response.Content.ReadAsStringAsync(cancellationToken));
    }

    [Fact]
    public void Startup_without_a_connection_string_fails_and_names_the_variable()
    {
        using var factory = api.Factory.WithWebHostBuilder(builder => builder
            .UseSetting("ConnectionStrings:Database", ""));

        var exception = Assert.Throws<InvalidOperationException>(() => factory.CreateClient());

        Assert.Contains("ConnectionStrings__Database", exception.Message);
    }
}
