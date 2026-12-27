using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using VetClinic.Domain.Users;

namespace VetClinic.IntegrationTests;

/// <summary>The API of <see cref="ApiFixture"/> with a clock that always shows <see cref="Now"/>.</summary>
public sealed class FixedTimeApi(ApiFixture api) : IAsyncDisposable
{
    public static readonly DateTimeOffset Now = new(2030, 1, 7, 9, 0, 0, TimeSpan.Zero);

    private readonly WebApplicationFactory<Program> _factory = api.Factory.WithWebHostBuilder(builder => builder
        .ConfigureTestServices(services => services.AddSingleton<TimeProvider>(new FixedClock(Now))));

    public HttpClient CreateClient() => _factory.CreateClient();

    /// <summary>
    /// A client that is signed in as the seeded account of this role. The token comes from the API with the real
    /// clock, because the expiry of a token is always checked against the real time.
    /// </summary>
    public Task<HttpClient> CreateClientAsync(Role role) => CreateClientAsync(ApiFixture.SeededEmail(role));

    /// <summary>The same for any account that has the password of the fixture.</summary>
    public async Task<HttpClient> CreateClientAsync(string email)
    {
        using var signedIn = await api.SignedInAsync(api.CreateClient(), email);
        var client = CreateClient();
        client.DefaultRequestHeaders.Authorization = signedIn.DefaultRequestHeaders.Authorization;
        return client;
    }

    public ValueTask DisposeAsync() => _factory.DisposeAsync();
}
