using VetClinic.Application.Pets;
using VetClinic.WebApi.Auth;

namespace VetClinic.WebApi.Endpoints;

public static class PetEndpoints
{
    public static IEndpointRouteBuilder MapPetEndpoints(this IEndpointRouteBuilder endpoints)
    {
        // Also for pet owners, whom the handlers limit to their own records (BR-19).
        var reads = endpoints.MapGroup("/api/pets").RequireAuthorization(Policies.AnyRole);
        var writes = endpoints.MapGroup("/api/pets").RequireAuthorization(Policies.Administrator);

        reads.MapGet("/", async (
            string? search, Guid? ownerId, SearchPetsHandler handler, CancellationToken cancellationToken) =>
        {
            var list = await handler.HandleAsync(search, ownerId, cancellationToken);
            return TypedResults.Ok(list.Select(ToResponse).ToList());
        });

        reads.MapGet("/{id:guid}", async (Guid id, GetPetHandler handler, CancellationToken cancellationToken) =>
            TypedResults.Ok(ToResponse(await handler.HandleAsync(id, cancellationToken))));

        reads.MapGet("/{id:guid}/history", async (
            Guid id, GetPetHistoryHandler handler, CancellationToken cancellationToken) =>
            TypedResults.Ok(ToResponse(await handler.HandleAsync(id, cancellationToken))));

        writes.MapPost("/", async (
            CreatePetRequest request, CreatePetHandler handler, CancellationToken cancellationToken) =>
        {
            var fields = new PetFields(
                request.Name,
                request.Species,
                request.Breed,
                request.Sex,
                request.DateOfBirth,
                request.Coloring,
                request.ChipNumber);
            var pet = await handler.HandleAsync(request.OwnerId, fields, cancellationToken);
            return TypedResults.Created($"/api/pets/{pet.Id}", ToResponse(pet));
        });

        writes.MapPut("/{id:guid}", async (
            Guid id, UpdatePetRequest request, UpdatePetHandler handler, CancellationToken cancellationToken) =>
        {
            var fields = new PetFields(
                request.Name,
                request.Species,
                request.Breed,
                request.Sex,
                request.DateOfBirth,
                request.Coloring,
                request.ChipNumber);
            return TypedResults.Ok(ToResponse(await handler.HandleAsync(id, fields, cancellationToken)));
        });

        writes.MapDelete("/{id:guid}", async (
            Guid id, DeletePetHandler handler, CancellationToken cancellationToken) =>
        {
            await handler.HandleAsync(id, cancellationToken);
            return TypedResults.NoContent();
        });

        return endpoints;
    }

    private static PetHistoryResponse ToResponse(PetHistory history) => new(
        [.. history.Appointments.Select(appointment => new PetHistoryAppointmentResponse(
            appointment.Id,
            appointment.StartTime,
            appointment.VeterinarianId,
            appointment.VeterinarianName,
            appointment.Status.ToString(),
            appointment.Diagnosis))],
        [.. history.Weights.Select(weight => new PetHistoryWeightResponse(
            weight.AppointmentId, weight.StartTime, weight.Weight))],
        [.. history.Vaccinations.Select(vaccination => new PetHistoryVaccinationResponse(
            vaccination.LineItemId,
            vaccination.AppointmentId,
            vaccination.StartTime,
            vaccination.Name,
            vaccination.Quantity))]);

    private static PetResponse ToResponse(PetDetails pet) => new(
        pet.Id,
        pet.OwnerId,
        pet.OwnerName,
        pet.Name,
        pet.Species.ToString(),
        pet.Breed,
        pet.Sex.ToString(),
        pet.DateOfBirth,
        pet.Coloring,
        pet.ChipNumber,
        pet.IsDeleted);
}
