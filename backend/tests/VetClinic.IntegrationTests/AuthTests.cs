using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using VetClinic.Application.Auth;
using VetClinic.Domain.Users;
using VetClinic.Infrastructure.Persistence;
using VetClinic.WebApi.Endpoints;

namespace VetClinic.IntegrationTests;

public class AuthTests(ApiFixture api)
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    // AC-2
    [Theory]
    [InlineData(Role.Administrator)]
    [InlineData(Role.Veterinarian)]
    [InlineData(Role.PetOwner)]
    public async Task Seeded_account_signs_in_and_me_returns_its_role(Role role)
    {
        using var client = await api.CreateClientAsync(role);

        var me = await client.GetFromJsonAsync<CurrentUserResponse>("/api/auth/me", Cancellation);

        Assert.Equal(role.ToString(), me!.Role);
        Assert.Equal(ApiFixture.SeededEmail(role), me.Email);
        Assert.Equal(role != Role.PetOwner, me.EmployeeId is not null);
    }

    [Fact]
    public async Task Sign_in_ignores_the_letter_case_of_the_email()
    {
        using var client = api.CreateClient();

        var response = await SignInAsync(
            client, ApiFixture.SeededEmail(Role.Veterinarian).ToUpperInvariant(), api.Password);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Wrong_password_and_unknown_email_return_the_same_401()
    {
        using var client = api.CreateClient();

        var wrongPassword = await SignInAsync(client, ApiFixture.SeededEmail(Role.Administrator), "wrong-password");
        var unknownEmail = await SignInAsync(client, "nobody@test.local", api.Password);

        Assert.Equal(
            await ReadProblemDetailAsync(wrongPassword, HttpStatusCode.Unauthorized),
            await ReadProblemDetailAsync(unknownEmail, HttpStatusCode.Unauthorized));
    }

    [Fact]
    public async Task Sign_in_with_an_unknown_email_still_verifies_the_password()
    {
        var recorder = new RecordingPasswordHashing(api.Factory.Services.GetRequiredService<IPasswordHashing>());
        await using var factory = api.Factory.WithWebHostBuilder(builder => builder
            .ConfigureTestServices(services => services.AddSingleton<IPasswordHashing>(recorder)));
        using var client = factory.CreateClient();

        var response = await SignInAsync(client, "nobody@test.local", api.Password);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal((recorder.DummyHash, api.Password), Assert.Single(recorder.Verifications));
    }

    [Theory]
    [InlineData(null, "some-password", "email")]
    [InlineData("  ", "some-password", "email")]
    [InlineData("admin@vetclinic.local", null, "password")]
    [InlineData("admin@vetclinic.local", "", "password")]
    public async Task Sign_in_with_a_missing_field_returns_400_naming_it(string? email, string? password, string field)
    {
        using var client = api.CreateClient();

        var response = await SignInAsync(client, email, password);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>(Cancellation);
        Assert.True(problem.GetProperty("errors").TryGetProperty(field, out _));
    }

    [Theory]
    [InlineData("/api/auth/me")]
    [InlineData("/api/no-such-route")]
    public async Task Request_without_a_token_returns_401_as_problem_details(string path)
    {
        using var client = api.CreateClient();

        var response = await client.GetAsync(path, Cancellation);

        await ReadProblemDetailAsync(response, HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Token_with_an_altered_signature_returns_401()
    {
        using var client = await api.CreateClientAsync(Role.Administrator);
        var token = client.DefaultRequestHeaders.Authorization!.Parameter!;
        var signatureStart = token.LastIndexOf('.') + 1;
        var altered = token[..signatureStart] + (token[signatureStart] == 'A' ? 'B' : 'A') + token[(signatureStart + 1)..];
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", altered);

        var response = await client.GetAsync("/api/auth/me", Cancellation);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Expired_token_returns_401()
    {
        // The issuer takes its time from the injected clock, so this token was issued and has expired long ago.
        var longAgo = new FixedClock(new DateTimeOffset(2020, 1, 1, 0, 0, 0, TimeSpan.Zero));
        await using var factory = api.Factory.WithWebHostBuilder(builder => builder
            .ConfigureTestServices(services => services.AddSingleton<TimeProvider>(longAgo)));
        using var client = await api.SignedInAsync(factory.CreateClient(), ApiFixture.SeededEmail(Role.Administrator));

        var response = await client.GetAsync("/api/auth/me", Cancellation);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    // BR-20, AC-14
    [Theory]
    [InlineData(Role.Administrator)]
    [InlineData(Role.Veterinarian)]
    public async Task Deactivated_employee_loses_the_issued_token_and_cannot_sign_in(Role role)
    {
        var user = await api.CreateUserAsync(role);
        using var client = await api.SignedInAsync(api.CreateClient(), user.Email);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/auth/me", Cancellation)).StatusCode);

        await using (var scope = api.Factory.Services.CreateAsyncScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await dbContext.Employees.Where(employee => employee.UserId == user.Id)
                .ExecuteUpdateAsync(set => set.SetProperty(employee => employee.IsActive, false), Cancellation);
        }

        var withIssuedToken = await client.GetAsync("/api/auth/me", Cancellation);
        var newSignIn = await SignInAsync(client, user.Email, api.Password);

        await ReadProblemDetailAsync(withIssuedToken, HttpStatusCode.Unauthorized);
        await ReadProblemDetailAsync(newSignIn, HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Staff_account_without_an_employee_record_cannot_sign_in()
    {
        var user = await api.CreateUserAsync(Role.Veterinarian, withEmployee: false);
        using var client = api.CreateClient();

        var response = await SignInAsync(client, user.Email, api.Password);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Token_of_a_removed_account_returns_401()
    {
        var user = await api.CreateUserAsync(Role.PetOwner);
        using var client = await api.SignedInAsync(api.CreateClient(), user.Email);

        await using (var scope = api.Factory.Services.CreateAsyncScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await dbContext.Users.Where(stored => stored.Id == user.Id).ExecuteDeleteAsync(Cancellation);
        }

        var response = await client.GetAsync("/api/auth/me", Cancellation);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    private static Task<HttpResponseMessage> SignInAsync(HttpClient client, string? email, string? password) =>
        client.PostAsJsonAsync("/api/auth/login", new LoginRequest(email, password), Cancellation);

    private static async Task<string?> ReadProblemDetailAsync(HttpResponseMessage response, HttpStatusCode expected)
    {
        Assert.Equal(expected, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>(Cancellation);
        return problem.TryGetProperty("detail", out var detail) ? detail.GetString() : null;
    }

    private sealed class RecordingPasswordHashing(IPasswordHashing inner) : IPasswordHashing
    {
        public List<(string Hash, string Password)> Verifications { get; } = [];

        public string DummyHash => inner.DummyHash;

        public string Hash(string password) => inner.Hash(password);

        public bool Matches(string passwordHash, string password)
        {
            Verifications.Add((passwordHash, password));
            return inner.Matches(passwordHash, password);
        }
    }

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
