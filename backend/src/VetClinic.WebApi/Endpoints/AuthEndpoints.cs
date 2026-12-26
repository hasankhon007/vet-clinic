using VetClinic.Application.Auth;
using VetClinic.Domain.Clinic;
using VetClinic.WebApi.Auth;

namespace VetClinic.WebApi.Endpoints;

public static class AuthEndpoints
{
    public static IEndpointRouteBuilder MapAuthEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/auth");

        group.MapPost("/login", async (LoginRequest request, SignInHandler handler, CancellationToken cancellationToken) =>
        {
            var token = await handler.HandleAsync(request.Email, request.Password, cancellationToken);
            return TypedResults.Ok(new LoginResponse(token.Value, token.ExpiresAt));
        }).AllowAnonymous();

        group.MapGet("/me", async (
            GetCurrentUserHandler handler, ClinicTimeZone clinic, CancellationToken cancellationToken) =>
        {
            var user = await handler.HandleAsync(cancellationToken);
            return TypedResults.Ok(
                new CurrentUserResponse(user.Id, user.Email, user.Role.ToString(), user.EmployeeId, clinic.Id));
        }).RequireAuthorization(Policies.AnyRole);

        return endpoints;
    }
}
