using VetClinic.Application.Appointments;
using VetClinic.Application.Audit;
using VetClinic.Application.Auth;
using VetClinic.Application.Catalog;
using VetClinic.Application.Employees;
using VetClinic.Application.Owners;
using VetClinic.Application.Pets;
using VetClinic.Infrastructure;
using VetClinic.WebApi.Auth;
using VetClinic.WebApi.Endpoints;
using VetClinic.WebApi.Errors;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<ApplicationExceptionHandler>();
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddRolePolicies();
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentUser, HttpCurrentUser>();
builder.Services.AddScoped<SignInHandler>();
builder.Services.AddScoped<GetCurrentUserHandler>();
builder.Services.AddScoped<ListEmployeesHandler>();
builder.Services.AddScoped<GetEmployeeHandler>();
builder.Services.AddScoped<CreateEmployeeHandler>();
builder.Services.AddScoped<UpdateEmployeeHandler>();
builder.Services.AddScoped<DeactivateEmployeeHandler>();
builder.Services.AddScoped<ListVeterinariansHandler>();
builder.Services.AddScoped<SearchOwnersHandler>();
builder.Services.AddScoped<GetOwnerHandler>();
builder.Services.AddScoped<CreateOwnerHandler>();
builder.Services.AddScoped<UpdateOwnerHandler>();
builder.Services.AddScoped<CreateOwnerLoginHandler>();
builder.Services.AddScoped<DeleteOwnerHandler>();
builder.Services.AddScoped<SearchPetsHandler>();
builder.Services.AddScoped<GetPetHandler>();
builder.Services.AddScoped<GetPetHistoryHandler>();
builder.Services.AddScoped<CreatePetHandler>();
builder.Services.AddScoped<UpdatePetHandler>();
builder.Services.AddScoped<DeletePetHandler>();
builder.Services.AddScoped<ListServicesHandler>();
builder.Services.AddScoped<GetServiceHandler>();
builder.Services.AddScoped<CreateServiceHandler>();
builder.Services.AddScoped<UpdateServiceHandler>();
builder.Services.AddScoped<SetServiceActiveHandler>();
builder.Services.AddScoped<ListMedicationsHandler>();
builder.Services.AddScoped<GetMedicationHandler>();
builder.Services.AddScoped<CreateMedicationHandler>();
builder.Services.AddScoped<UpdateMedicationHandler>();
builder.Services.AddScoped<SetMedicationActiveHandler>();
builder.Services.AddScoped<ListAppointmentsHandler>();
builder.Services.AddScoped<GetAppointmentHandler>();
builder.Services.AddScoped<BookAppointmentHandler>();
builder.Services.AddScoped<RescheduleAppointmentHandler>();
builder.Services.AddScoped<TransitionAppointmentHandler>();
builder.Services.AddScoped<UpdateMedicalRecordHandler>();
builder.Services.AddScoped<AddLineItemHandler>();
builder.Services.AddScoped<ChangeLineItemHandler>();
builder.Services.AddScoped<RemoveLineItemHandler>();
builder.Services.AddScoped<AddPrescriptionHandler>();
builder.Services.AddScoped<ChangePrescriptionHandler>();
builder.Services.AddScoped<RemovePrescriptionHandler>();
builder.Services.AddScoped<RecordPaymentHandler>();
builder.Services.AddScoped<GetAuditLogHandler>();

var app = builder.Build();

// Gives error responses that have no body, such as an unknown route, a problem details body.
app.UseStatusCodePages(context => Results
    .Problem(statusCode: context.HttpContext.Response.StatusCode)
    .ExecuteAsync(context.HttpContext));
app.UseExceptionHandler();
// Added here, after the error handling, so that 401 and 403 also get a problem details body.
app.UseAuthentication();
app.UseAuthorization();

app.MapHealthChecks("/api/health").AllowAnonymous();
app.MapAuthEndpoints();
app.MapEmployeeEndpoints();
app.MapOwnerEndpoints();
app.MapPetEndpoints();
app.MapServiceEndpoints();
app.MapMedicationEndpoints();
app.MapAppointmentEndpoints();

if (app.Environment.IsDevelopment())
{
    await app.Services.MigrateDatabaseAsync();
    await app.Services.SeedDevelopmentDataAsync();
}

app.Run();
