using Microsoft.AspNetCore.Authorization;
using VetClinic.Domain.Users;

namespace VetClinic.WebApi.Auth;

public static class AuthorizationSetup
{
    public static IServiceCollection AddRolePolicies(this IServiceCollection services)
    {
        services.AddAuthorizationBuilder()
            // An endpoint that declares nothing still requires a signed-in user.
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build())
            .AddPolicy(Policies.Administrator, policy => policy.RequireRole(nameof(Role.Administrator)))
            .AddPolicy(Policies.Veterinarian, policy => policy.RequireRole(nameof(Role.Veterinarian)))
            .AddPolicy(Policies.Staff, policy => policy.RequireRole(nameof(Role.Administrator), nameof(Role.Veterinarian)))
            .AddPolicy(Policies.AnyRole, policy => policy.RequireRole(Enum.GetNames<Role>()));

        return services;
    }
}
