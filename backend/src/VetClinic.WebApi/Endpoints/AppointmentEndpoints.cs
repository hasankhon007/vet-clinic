using VetClinic.Application.Appointments;
using VetClinic.Application.Audit;
using VetClinic.Application.Auth;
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
            ICurrentUser currentUser,
            CancellationToken cancellationToken) =>
        {
            var query = new AppointmentQuery(status, from, to, veterinarianId, petId, page, pageSize);
            var list = await handler.HandleAsync(query, cancellationToken);
            return TypedResults.Ok(new AppointmentListResponse(
                list.Items.Select(item => ToResponse(item, currentUser)).ToList(), list.Page, list.PageSize, list.TotalCount));
        });

        reads.MapGet("/{id:guid}", async (
            Guid id, GetAppointmentHandler handler, ICurrentUser currentUser, CancellationToken cancellationToken) =>
            TypedResults.Ok(ToResponse(await handler.HandleAsync(id, cancellationToken), currentUser)));

        // For all staff, because the state machine decides which of them may ask for which transition.
        endpoints.MapPost("/api/appointments/{id:guid}/transitions", async (
            Guid id,
            TransitionRequest request,
            TransitionAppointmentHandler handler,
            ICurrentUser currentUser,
            CancellationToken cancellationToken) =>
        {
            var appointment = await handler.HandleAsync(id, request.To, request.Reason, cancellationToken);
            return TypedResults.Ok(ToResponse(appointment, currentUser));
        }).RequireAuthorization(Policies.Staff);

        // A5
        endpoints.MapGet("/api/appointments/{id:guid}/audit", async (
            Guid id, GetAuditLogHandler handler, CancellationToken cancellationToken) =>
        {
            var entries = await handler.HandleAsync(id, cancellationToken);
            return TypedResults.Ok(entries.Select(ToResponse).ToList());
        }).RequireAuthorization(Policies.Administrator);

        writes.MapPost("/", async (
            BookAppointmentRequest request,
            BookAppointmentHandler handler,
            ICurrentUser currentUser,
            CancellationToken cancellationToken) =>
        {
            var fields = new AppointmentFields(
                request.VeterinarianId, request.StartTime, request.DurationMinutes, request.Complaint);
            var appointment = await handler.HandleAsync(request.PetId, fields, cancellationToken);
            return TypedResults.Created($"/api/appointments/{appointment.Id}", ToResponse(appointment, currentUser));
        });

        writes.MapPut("/{id:guid}", async (
            Guid id,
            RescheduleAppointmentRequest request,
            RescheduleAppointmentHandler handler,
            ICurrentUser currentUser,
            CancellationToken cancellationToken) =>
        {
            var fields = new AppointmentFields(
                request.VeterinarianId, request.StartTime, request.DurationMinutes, request.Complaint);
            return TypedResults.Ok(ToResponse(await handler.HandleAsync(id, fields, cancellationToken), currentUser));
        });

        return endpoints;
    }

    private static AppointmentResponse ToResponse(AppointmentDetails appointment, ICurrentUser currentUser) => new(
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
        appointment.CanBeRescheduled,
        appointment.AvailableTransitionsFor(currentUser)
            .Select(transition => new AvailableTransitionResponse(transition.To.ToString(), transition.RequiresReason))
            .ToList());

    private static AuditEntryResponse ToResponse(AuditEntryDetails entry) => new(
        entry.Id,
        entry.UserId,
        entry.UserName,
        entry.Time,
        entry.Action.ToString(),
        entry.OldValue,
        entry.NewValue,
        entry.Reason);
}
