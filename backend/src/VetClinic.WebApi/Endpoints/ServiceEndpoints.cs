using VetClinic.Application.Catalog;
using VetClinic.WebApi.Auth;

namespace VetClinic.WebApi.Endpoints;

public static class ServiceEndpoints
{
    // BR-17: there is no delete endpoint.
    public static IEndpointRouteBuilder MapServiceEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var reads = endpoints.MapGroup("/api/services").RequireAuthorization(Policies.Staff);
        var writes = endpoints.MapGroup("/api/services").RequireAuthorization(Policies.Administrator);

        reads.MapGet("/", async (bool? active, ListServicesHandler handler, CancellationToken cancellationToken) =>
        {
            var list = await handler.HandleAsync(active, cancellationToken);
            return TypedResults.Ok(list.Select(ToResponse).ToList());
        });

        reads.MapGet("/{id:guid}", async (Guid id, GetServiceHandler handler, CancellationToken cancellationToken) =>
            TypedResults.Ok(ToResponse(await handler.HandleAsync(id, cancellationToken))));

        writes.MapPost("/", async (
            ServiceRequest request, CreateServiceHandler handler, CancellationToken cancellationToken) =>
        {
            var service = await handler.HandleAsync(ToFields(request), cancellationToken);
            return TypedResults.Created($"/api/services/{service.Id}", ToResponse(service));
        });

        writes.MapPut("/{id:guid}", async (
            Guid id, ServiceRequest request, UpdateServiceHandler handler, CancellationToken cancellationToken) =>
            TypedResults.Ok(ToResponse(await handler.HandleAsync(id, ToFields(request), cancellationToken))));

        writes.MapPost("/{id:guid}/activate", async (
            Guid id, SetServiceActiveHandler handler, CancellationToken cancellationToken) =>
            TypedResults.Ok(ToResponse(await handler.HandleAsync(id, isActive: true, cancellationToken))));

        writes.MapPost("/{id:guid}/deactivate", async (
            Guid id, SetServiceActiveHandler handler, CancellationToken cancellationToken) =>
            TypedResults.Ok(ToResponse(await handler.HandleAsync(id, isActive: false, cancellationToken))));

        return endpoints;
    }

    private static ServiceFields ToFields(ServiceRequest request) => new(
        request.Code,
        request.Name,
        request.Category,
        request.DurationMinutes,
        request.Price);

    private static ServiceResponse ToResponse(ServiceDetails service) => new(
        service.Id,
        service.Code,
        service.Name,
        service.Category.ToString(),
        service.DurationMinutes,
        service.Price,
        service.IsActive);
}
