using VetClinic.Application.Owners;
using VetClinic.WebApi.Auth;

namespace VetClinic.WebApi.Endpoints;

public static class OwnerEndpoints
{
    public static IEndpointRouteBuilder MapOwnerEndpoints(this IEndpointRouteBuilder endpoints)
    {
        // Also for pet owners, whom the handlers limit to their own records (BR-19).
        var reads = endpoints.MapGroup("/api/owners").RequireAuthorization(Policies.AnyRole);
        var writes = endpoints.MapGroup("/api/owners").RequireAuthorization(Policies.Administrator);

        reads.MapGet("/", async (string? search, SearchOwnersHandler handler, CancellationToken cancellationToken) =>
        {
            var list = await handler.HandleAsync(search, cancellationToken);
            return TypedResults.Ok(list.Select(ToResponse).ToList());
        });

        reads.MapGet("/{id:guid}", async (Guid id, GetOwnerHandler handler, CancellationToken cancellationToken) =>
            TypedResults.Ok(ToResponse(await handler.HandleAsync(id, cancellationToken))));

        writes.MapPost("/", async (
            OwnerRequest request, CreateOwnerHandler handler, CancellationToken cancellationToken) =>
        {
            var owner = await handler.HandleAsync(ToFields(request), cancellationToken);
            return TypedResults.Created($"/api/owners/{owner.Id}", ToResponse(owner));
        });

        writes.MapPut("/{id:guid}", async (
            Guid id, OwnerRequest request, UpdateOwnerHandler handler, CancellationToken cancellationToken) =>
            TypedResults.Ok(ToResponse(await handler.HandleAsync(id, ToFields(request), cancellationToken))));

        writes.MapPost("/{id:guid}/login", async (
            Guid id, CreateOwnerLoginRequest request, CreateOwnerLoginHandler handler, CancellationToken cancellationToken) =>
        {
            var owner = await handler.HandleAsync(id, request.Email, request.Password, cancellationToken);
            return TypedResults.Ok(ToResponse(owner));
        });

        writes.MapDelete("/{id:guid}", async (
            Guid id, DeleteOwnerHandler handler, CancellationToken cancellationToken) =>
        {
            await handler.HandleAsync(id, cancellationToken);
            return TypedResults.NoContent();
        });

        return endpoints;
    }

    private static OwnerFields ToFields(OwnerRequest request) => new(request.FullName, request.Phone, request.Email);

    private static OwnerResponse ToResponse(OwnerDetails owner) =>
        new(owner.Id, owner.FullName, owner.Phone, owner.Email, owner.LoginEmail, owner.IsDeleted);
}
