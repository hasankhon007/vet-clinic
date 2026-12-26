using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using VetClinic.Domain.Users;
using VetClinic.WebApi.Auth;

namespace VetClinic.IntegrationTests;

// BR-18. No business endpoint restricts roles yet, so the application's policies are applied to test routes.
public class RolePolicyTests(ApiFixture api)
{
    [Theory]
    [InlineData(Policies.Administrator, Role.Administrator, HttpStatusCode.OK)]
    [InlineData(Policies.Administrator, Role.Veterinarian, HttpStatusCode.Forbidden)]
    [InlineData(Policies.Administrator, Role.PetOwner, HttpStatusCode.Forbidden)]
    [InlineData(Policies.Veterinarian, Role.Administrator, HttpStatusCode.Forbidden)]
    [InlineData(Policies.Veterinarian, Role.Veterinarian, HttpStatusCode.OK)]
    [InlineData(Policies.Veterinarian, Role.PetOwner, HttpStatusCode.Forbidden)]
    [InlineData(Policies.Staff, Role.Administrator, HttpStatusCode.OK)]
    [InlineData(Policies.Staff, Role.Veterinarian, HttpStatusCode.OK)]
    [InlineData(Policies.Staff, Role.PetOwner, HttpStatusCode.Forbidden)]
    [InlineData(Policies.AnyRole, Role.Administrator, HttpStatusCode.OK)]
    [InlineData(Policies.AnyRole, Role.Veterinarian, HttpStatusCode.OK)]
    [InlineData(Policies.AnyRole, Role.PetOwner, HttpStatusCode.OK)]
    public async Task Role_policy_admits_only_its_roles(string policy, Role role, HttpStatusCode expected)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var factory = CreateFactory();
        using var client = await api.SignedInAsync(factory.CreateClient(), ApiFixture.SeededEmail(role));

        var response = await client.GetAsync($"/test-policies/{policy}", cancellationToken);

        Assert.Equal(expected, response.StatusCode);
    }

    [Theory]
    [InlineData(Policies.AnyRole)]
    [InlineData("undeclared")]
    public async Task Test_route_without_a_token_returns_401(string route)
    {
        await using var factory = CreateFactory();
        using var client = factory.CreateClient();

        var response = await client.GetAsync($"/test-policies/{route}", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    private Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<Program> CreateFactory() =>
        api.Factory.WithWebHostBuilder(builder => builder
            .ConfigureServices(services => services.AddSingleton<IStartupFilter, PolicyRoutes>()));

    /// <summary>One route per policy, in a branch that uses the application's authentication and authorization.</summary>
    private sealed class PolicyRoutes : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            app.Map("/test-policies", branch =>
            {
                branch.UseRouting();
                branch.UseAuthentication();
                branch.UseAuthorization();
                branch.UseEndpoints(endpoints =>
                {
                    foreach (var policy in new[] { Policies.Administrator, Policies.Veterinarian, Policies.Staff, Policies.AnyRole })
                    {
                        endpoints.MapGet($"/{policy}", () => Results.Ok()).RequireAuthorization(policy);
                    }

                    endpoints.MapGet("/undeclared", () => Results.Ok());
                });
            });
            next(app);
        };
    }
}
