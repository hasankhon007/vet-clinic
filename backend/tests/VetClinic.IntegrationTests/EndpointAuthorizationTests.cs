using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Infrastructure;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using VetClinic.Domain.Users;

namespace VetClinic.IntegrationTests;

// BR-18: a new endpoint must not appear without a role requirement.
public class EndpointAuthorizationTests(ApiFixture api)
{
    private static readonly string[] PublicRoutes = ["/api/health", "/api/auth/login"];

    [Fact]
    public async Task Every_endpoint_except_health_and_login_requires_a_role()
    {
        var endpoints = Endpoints();
        Assert.Contains(endpoints, endpoint => Route(endpoint) == "/api/auth/me");

        var withoutRole = new List<string>();
        foreach (var endpoint in endpoints.Where(endpoint => !PublicRoutes.Contains(Route(endpoint))))
        {
            if (endpoint.Metadata.GetMetadata<IAllowAnonymous>() is not null || (await AllowedRolesAsync(endpoint)).Count == 0)
            {
                withoutRole.Add(endpoint.DisplayName ?? Route(endpoint));
            }
        }

        Assert.Empty(withoutRole);
    }

    [Fact]
    public void Health_and_login_are_public()
    {
        var endpoints = Endpoints();

        Assert.All(PublicRoutes, route => Assert.NotNull(
            Assert.Single(endpoints, endpoint => Route(endpoint) == route).Metadata.GetMetadata<IAllowAnonymous>()));
    }

    [Fact]
    public async Task Current_user_endpoint_allows_all_three_roles()
    {
        var endpoint = Assert.Single(Endpoints(), endpoint => Route(endpoint) == "/api/auth/me");

        var roles = await AllowedRolesAsync(endpoint);

        Assert.Equal(Enum.GetNames<Role>().Order(), roles.Order());
    }

    private List<RouteEndpoint> Endpoints() =>
        api.Factory.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>().ToList();

    private static string Route(RouteEndpoint endpoint) => "/" + endpoint.RoutePattern.RawText!.TrimStart('/');

    private async Task<List<string>> AllowedRolesAsync(RouteEndpoint endpoint)
    {
        var policy = await AuthorizationPolicy.CombineAsync(
            api.Factory.Services.GetRequiredService<IAuthorizationPolicyProvider>(),
            endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>());

        return policy?.Requirements.OfType<RolesAuthorizationRequirement>()
            .SelectMany(requirement => requirement.AllowedRoles).ToList() ?? [];
    }
}
