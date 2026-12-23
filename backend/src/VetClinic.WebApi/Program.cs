using VetClinic.Application.Auth;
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
builder.Services.AddScoped<ListVeterinariansHandler>();
builder.Services.AddScoped<SearchOwnersHandler>();
builder.Services.AddScoped<GetOwnerHandler>();
builder.Services.AddScoped<CreateOwnerHandler>();
builder.Services.AddScoped<UpdateOwnerHandler>();
builder.Services.AddScoped<CreateOwnerLoginHandler>();
builder.Services.AddScoped<SearchPetsHandler>();
builder.Services.AddScoped<GetPetHandler>();
builder.Services.AddScoped<CreatePetHandler>();
builder.Services.AddScoped<UpdatePetHandler>();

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

if (app.Environment.IsDevelopment())
{
    await app.Services.MigrateDatabaseAsync();
    await app.Services.SeedDevelopmentDataAsync();
}

app.Run();
