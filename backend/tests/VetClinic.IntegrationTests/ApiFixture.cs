using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.PostgreSql;
using VetClinic.Application.Auth;
using VetClinic.Domain.Users;
using VetClinic.Infrastructure.Persistence;
using VetClinic.Infrastructure.Persistence.Seeding;
using VetClinic.IntegrationTests;
using VetClinic.WebApi.Endpoints;

[assembly: AssemblyFixture(typeof(ApiFixture))]

namespace VetClinic.IntegrationTests;

/// <summary>The API on a real PostgreSQL database. One container is shared by the whole test run.</summary>
public sealed class ApiFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer _database = new PostgreSqlBuilder("postgres:17").Build();
    private WebApplicationFactory<Program>? _factory;

    public WebApplicationFactory<Program> Factory =>
        _factory ?? throw new InvalidOperationException("The fixture is not initialised.");

    public string ConnectionString => _database.GetConnectionString();

    /// <summary>Password of the seeded accounts and of the accounts that tests create. New on every run.</summary>
    public string Password { get; } = RandomText();

    private string SigningKey { get; } = RandomText();

    public HttpClient CreateClient() => Factory.CreateClient();

    /// <summary>A client that is signed in as the seeded account of this role.</summary>
    public Task<HttpClient> CreateClientAsync(Role role) => SignedInAsync(CreateClient(), SeededEmail(role));

    /// <summary>Signs in and makes the client send the token. Works for clients of derived factories too.</summary>
    public async Task<HttpClient> SignedInAsync(HttpClient client, string email)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var response = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest(email, Password), cancellationToken);
        response.EnsureSuccessStatusCode();
        var login = await response.Content.ReadFromJsonAsync<LoginResponse>(cancellationToken);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login!.AccessToken);
        return client;
    }

    public static string SeededEmail(Role role) => role switch
    {
        Role.Administrator => DevelopmentAccounts.AdministratorEmail,
        Role.Veterinarian => DevelopmentAccounts.VeterinarianEmail,
        _ => DevelopmentAccounts.PetOwnerEmail,
    };

    /// <summary>Stores a new account, with an employee record for staff, for a test that changes it.</summary>
    public async Task<User> CreateUserAsync(Role role, bool withEmployee = true)
    {
        await using var scope = Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var passwords = scope.ServiceProvider.GetRequiredService<IPasswordHashing>();

        var user = new User($"{Guid.NewGuid():N}@test.local", passwords.Hash(Password), role);
        dbContext.Users.Add(user);
        if (withEmployee && role != Role.PetOwner)
        {
            dbContext.Employees.Add(new Employee("Test Employee", user));
        }

        await dbContext.SaveChangesAsync(TestContext.Current.CancellationToken);
        return user;
    }

    public async ValueTask InitializeAsync()
    {
        await _database.StartAsync();
        // Development applies the migrations at startup. UseSetting wins over an exported .env.
        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder => builder
            .UseEnvironment("Development")
            .UseSetting("ConnectionStrings:Database", ConnectionString)
            .UseSetting("Jwt:SigningKey", SigningKey)
            .UseSetting("Seed:Password", Password));
        // Started here, so that derived factories find the schema and the seeded accounts already there.
        _ = _factory.Services;
    }

    public async ValueTask DisposeAsync()
    {
        if (_factory is not null)
        {
            await _factory.DisposeAsync();
        }

        await _database.DisposeAsync();
    }

    private static string RandomText() => Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
}
