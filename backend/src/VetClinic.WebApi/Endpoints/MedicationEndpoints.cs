using VetClinic.Application.Catalog;
using VetClinic.WebApi.Auth;

namespace VetClinic.WebApi.Endpoints;

public static class MedicationEndpoints
{
    // BR-17: there is no delete endpoint.
    public static IEndpointRouteBuilder MapMedicationEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var reads = endpoints.MapGroup("/api/medications").RequireAuthorization(Policies.Staff);
        var writes = endpoints.MapGroup("/api/medications").RequireAuthorization(Policies.Administrator);

        reads.MapGet("/", async (bool? active, ListMedicationsHandler handler, CancellationToken cancellationToken) =>
        {
            var list = await handler.HandleAsync(active, cancellationToken);
            return TypedResults.Ok(list.Select(ToResponse).ToList());
        });

        reads.MapGet("/{id:guid}", async (Guid id, GetMedicationHandler handler, CancellationToken cancellationToken) =>
            TypedResults.Ok(ToResponse(await handler.HandleAsync(id, cancellationToken))));

        writes.MapPost("/", async (
            MedicationRequest request, CreateMedicationHandler handler, CancellationToken cancellationToken) =>
        {
            var medication = await handler.HandleAsync(ToFields(request), cancellationToken);
            return TypedResults.Created($"/api/medications/{medication.Id}", ToResponse(medication));
        });

        writes.MapPut("/{id:guid}", async (
            Guid id, MedicationRequest request, UpdateMedicationHandler handler, CancellationToken cancellationToken) =>
            TypedResults.Ok(ToResponse(await handler.HandleAsync(id, ToFields(request), cancellationToken))));

        writes.MapPost("/{id:guid}/activate", async (
            Guid id, SetMedicationActiveHandler handler, CancellationToken cancellationToken) =>
            TypedResults.Ok(ToResponse(await handler.HandleAsync(id, isActive: true, cancellationToken))));

        writes.MapPost("/{id:guid}/deactivate", async (
            Guid id, SetMedicationActiveHandler handler, CancellationToken cancellationToken) =>
            TypedResults.Ok(ToResponse(await handler.HandleAsync(id, isActive: false, cancellationToken))));

        return endpoints;
    }

    private static MedicationFields ToFields(MedicationRequest request) => new(
        request.Sku,
        request.Name,
        request.DosageForm,
        request.PurchasePrice,
        request.SalePrice);

    private static MedicationResponse ToResponse(MedicationDetails medication) => new(
        medication.Id,
        medication.Sku,
        medication.Name,
        medication.DosageForm,
        medication.PurchasePrice,
        medication.SalePrice,
        medication.IsActive);
}
