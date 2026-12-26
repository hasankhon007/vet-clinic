using VetClinic.Application.Appointments;
using VetClinic.WebApi.Auth;

namespace VetClinic.WebApi.Endpoints;

public static class AppointmentEndpoints
{
    public static IEndpointRouteBuilder MapAppointmentEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var reads = endpoints.MapGroup("/api/appointments").RequireAuthorization(Policies.Staff);
        var writes = endpoints.MapGroup("/api/appointments").RequireAuthorization(Policies.Administrator);

        reads.MapGet("/", async (
            string? status,
            string? from,
            string? to,
            Guid? veterinarianId,
            Guid? petId,
            int? page,
            int? pageSize,
            ListAppointmentsHandler handler,
            CancellationToken cancellationToken) =>
        {
            var query = new AppointmentQuery(status, from, to, veterinarianId, petId, page, pageSize);
            var list = await handler.HandleAsync(query, cancellationToken);
            return TypedResults.Ok(new AppointmentListResponse(
                list.Items.Select(ToResponse).ToList(), list.Page, list.PageSize, list.TotalCount));
        });

        reads.MapGet("/{id:guid}", async (
            Guid id, GetAppointmentHandler handler, CancellationToken cancellationToken) =>
            TypedResults.Ok(ToResponse(await handler.HandleAsync(id, cancellationToken))));

        writes.MapPost("/", async (
            BookAppointmentRequest request, BookAppointmentHandler handler, CancellationToken cancellationToken) =>
        {
            var fields = new AppointmentFields(
                request.VeterinarianId, request.StartTime, request.DurationMinutes, request.Complaint);
            var appointment = await handler.HandleAsync(request.PetId, fields, cancellationToken);
            return TypedResults.Created($"/api/appointments/{appointment.Id}", ToResponse(appointment));
        });

        writes.MapPut("/{id:guid}", async (
            Guid id,
            RescheduleAppointmentRequest request,
            RescheduleAppointmentHandler handler,
            CancellationToken cancellationToken) =>
        {
            var fields = new AppointmentFields(
                request.VeterinarianId, request.StartTime, request.DurationMinutes, request.Complaint);
            return TypedResults.Ok(ToResponse(await handler.HandleAsync(id, fields, cancellationToken)));
        });

        return endpoints;
    }

    private static AppointmentResponse ToResponse(AppointmentDetails appointment) => new(
        appointment.Id,
        appointment.PetId,
        appointment.PetName,
        appointment.VeterinarianId,
        appointment.VeterinarianName,
        appointment.AdministratorId,
        appointment.AdministratorName,
        appointment.StartTime,
        appointment.DurationMinutes,
        appointment.EndTime,
        appointment.Complaint,
        appointment.Status.ToString(),
        appointment.CanBeRescheduled);
}
