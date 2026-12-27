using VetClinic.Application.Appointments;
using VetClinic.Application.Audit;
using VetClinic.Application.Auth;
using VetClinic.WebApi.Auth;

namespace VetClinic.WebApi.Endpoints;

public static class AppointmentEndpoints
{
    public static IEndpointRouteBuilder MapAppointmentEndpoints(this IEndpointRouteBuilder endpoints)
    {
        // Also for pet owners, whom the handlers limit to their own records (BR-19).
        var reads = endpoints.MapGroup("/api/appointments").RequireAuthorization(Policies.AnyRole);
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
                list.Items.Select(item => ToListItem(item, currentUser)).ToList(), list.Page, list.PageSize, list.TotalCount));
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

        // BR-6: the domain decides whether this is the assigned veterinarian.
        endpoints.MapPut("/api/appointments/{id:guid}/medical-record", async (
            Guid id,
            MedicalRecordRequest request,
            UpdateMedicalRecordHandler handler,
            ICurrentUser currentUser,
            CancellationToken cancellationToken) =>
        {
            var fields = new MedicalRecordFields(
                request.Weight, request.Anamnesis, request.ExaminationNotes, request.Diagnosis);
            return TypedResults.Ok(ToResponse(await handler.HandleAsync(id, fields, cancellationToken), currentUser));
        }).RequireAuthorization(Policies.Veterinarian);

        // BR-6, as for the medical fields. Each answers with the appointment, which has the items and the total.
        var lineItems = endpoints.MapGroup("/api/appointments/{id:guid}/line-items")
            .RequireAuthorization(Policies.Veterinarian);

        lineItems.MapPost("/", async (
            Guid id,
            AddLineItemRequest request,
            AddLineItemHandler handler,
            ICurrentUser currentUser,
            CancellationToken cancellationToken) =>
        {
            var fields = new LineItemFields(request.ServiceId, request.MedicationId, request.Quantity);
            return TypedResults.Ok(ToResponse(await handler.HandleAsync(id, fields, cancellationToken), currentUser));
        });

        lineItems.MapPut("/{lineItemId:guid}", async (
            Guid id,
            Guid lineItemId,
            ChangeLineItemRequest request,
            ChangeLineItemHandler handler,
            ICurrentUser currentUser,
            CancellationToken cancellationToken) =>
        {
            var appointment = await handler.HandleAsync(id, lineItemId, request.Quantity, cancellationToken);
            return TypedResults.Ok(ToResponse(appointment, currentUser));
        });

        lineItems.MapDelete("/{lineItemId:guid}", async (
            Guid id,
            Guid lineItemId,
            RemoveLineItemHandler handler,
            ICurrentUser currentUser,
            CancellationToken cancellationToken) =>
            TypedResults.Ok(ToResponse(await handler.HandleAsync(id, lineItemId, cancellationToken), currentUser)));

        // BR-6, as for the line items. Each answers with the appointment.
        var prescriptions = endpoints.MapGroup("/api/appointments/{id:guid}/prescriptions")
            .RequireAuthorization(Policies.Veterinarian);

        prescriptions.MapPost("/", async (
            Guid id,
            AddPrescriptionRequest request,
            AddPrescriptionHandler handler,
            ICurrentUser currentUser,
            CancellationToken cancellationToken) =>
        {
            var fields = new PrescriptionFields(request.Dosage, request.Frequency, request.DurationDays);
            var appointment = await handler.HandleAsync(id, request.MedicationId, fields, cancellationToken);
            return TypedResults.Ok(ToResponse(appointment, currentUser));
        });

        prescriptions.MapPut("/{prescriptionId:guid}", async (
            Guid id,
            Guid prescriptionId,
            ChangePrescriptionRequest request,
            ChangePrescriptionHandler handler,
            ICurrentUser currentUser,
            CancellationToken cancellationToken) =>
        {
            var fields = new PrescriptionFields(request.Dosage, request.Frequency, request.DurationDays);
            var appointment = await handler.HandleAsync(id, prescriptionId, fields, cancellationToken);
            return TypedResults.Ok(ToResponse(appointment, currentUser));
        });

        prescriptions.MapDelete("/{prescriptionId:guid}", async (
            Guid id,
            Guid prescriptionId,
            RemovePrescriptionHandler handler,
            ICurrentUser currentUser,
            CancellationToken cancellationToken) =>
            TypedResults.Ok(ToResponse(
                await handler.HandleAsync(id, prescriptionId, cancellationToken), currentUser)));

        // BR-11. There is no route that changes or removes a payment.
        writes.MapPost("/{id:guid}/payments", async (
            Guid id,
            RecordPaymentRequest request,
            RecordPaymentHandler handler,
            ICurrentUser currentUser,
            CancellationToken cancellationToken) =>
            TypedResults.Ok(ToResponse(await handler.HandleAsync(id, request.Amount, cancellationToken), currentUser)));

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
            return TypedResults.Created($"/api/appointments/{appointment.Summary.Id}", ToResponse(appointment, currentUser));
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

    private static AppointmentResponse ToResponse(AppointmentDetails appointment, ICurrentUser currentUser)
    {
        var summary = appointment.Summary;
        return new(
            summary.Id,
            summary.PetId,
            summary.PetName,
            summary.VeterinarianId,
            summary.VeterinarianName,
            summary.AdministratorId,
            summary.AdministratorName,
            summary.StartTime,
            summary.DurationMinutes,
            summary.EndTime,
            summary.Complaint,
            summary.Weight,
            appointment.Anamnesis,
            appointment.ExaminationNotes,
            appointment.Diagnosis,
            summary.Status.ToString(),
            summary.CanBeRescheduledBy(currentUser),
            summary.MedicalRecordCanBeEditedBy(currentUser),
            AvailableTransitions(summary, currentUser),
            appointment.LineItems.Select(ToResponse).ToList(),
            appointment.Total,
            appointment.Prescriptions.Select(ToResponse).ToList(),
            appointment.Payments.Select(ToResponse).ToList(),
            appointment.Balance,
            appointment.PaymentCanBeRecordedBy(currentUser));
    }

    private static AppointmentListItemResponse ToListItem(AppointmentSummary appointment, ICurrentUser currentUser) => new(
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
        appointment.Weight,
        appointment.Status.ToString(),
        appointment.CanBeRescheduledBy(currentUser),
        appointment.MedicalRecordCanBeEditedBy(currentUser),
        AvailableTransitions(appointment, currentUser));

    private static List<AvailableTransitionResponse> AvailableTransitions(
        AppointmentSummary appointment, ICurrentUser currentUser) =>
        appointment.AvailableTransitionsFor(currentUser)
            .Select(transition => new AvailableTransitionResponse(transition.To.ToString(), transition.RequiresReason))
            .ToList();

    private static LineItemResponse ToResponse(LineItemDetails item) => new(
        item.Id,
        item.ServiceId,
        item.MedicationId,
        item.Code,
        item.Name,
        item.Quantity,
        item.UnitPrice,
        item.Amount,
        item.PerformerId,
        item.PerformerName);

    private static PrescriptionResponse ToResponse(PrescriptionDetails prescription) => new(
        prescription.Id,
        prescription.MedicationId,
        prescription.MedicationName,
        prescription.DosageForm,
        prescription.Dosage,
        prescription.Frequency,
        prescription.DurationDays);

    private static PaymentResponse ToResponse(PaymentDetails payment) =>
        new(payment.Id, payment.Amount, payment.Date, payment.RecordedById, payment.RecordedByName);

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
