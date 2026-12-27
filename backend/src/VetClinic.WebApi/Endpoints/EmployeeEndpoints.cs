using VetClinic.Application.Employees;
using VetClinic.WebApi.Auth;

namespace VetClinic.WebApi.Endpoints;

public static class EmployeeEndpoints
{
    public static IEndpointRouteBuilder MapEmployeeEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var employees = endpoints.MapGroup("/api/employees").RequireAuthorization(Policies.Administrator);

        employees.MapGet("/", async (ListEmployeesHandler handler, CancellationToken cancellationToken) =>
        {
            var list = await handler.HandleAsync(cancellationToken);
            return TypedResults.Ok(list.Select(ToResponse).ToList());
        });

        employees.MapGet("/{id:guid}", async (Guid id, GetEmployeeHandler handler, CancellationToken cancellationToken) =>
            TypedResults.Ok(ToResponse(await handler.HandleAsync(id, cancellationToken))));

        employees.MapPost("/", async (
            CreateEmployeeRequest request, CreateEmployeeHandler handler, CancellationToken cancellationToken) =>
        {
            var input = new NewEmployee(
                request.FullName, request.Role, request.Specialization, request.Email, request.Password);
            var employee = await handler.HandleAsync(input, cancellationToken);
            return TypedResults.Created($"/api/employees/{employee.Id}", ToResponse(employee));
        });

        employees.MapPut("/{id:guid}", async (
            Guid id, UpdateEmployeeRequest request, UpdateEmployeeHandler handler, CancellationToken cancellationToken) =>
        {
            var employee = await handler.HandleAsync(id, request.FullName, request.Specialization, cancellationToken);
            return TypedResults.Ok(ToResponse(employee));
        });

        employees.MapPost("/{id:guid}/deactivate", async (
            Guid id, DeactivateEmployeeHandler handler, CancellationToken cancellationToken) =>
            TypedResults.Ok(ToResponse(await handler.HandleAsync(id, cancellationToken))));

        endpoints.MapGet("/api/veterinarians", async (ListVeterinariansHandler handler, CancellationToken cancellationToken) =>
        {
            var list = await handler.HandleAsync(cancellationToken);
            return TypedResults.Ok(list
                .Select(veterinarian => new VeterinarianResponse(veterinarian.Id, veterinarian.FullName, veterinarian.IsActive))
                .ToList());
        }).RequireAuthorization(Policies.Staff);

        return endpoints;
    }

    private static EmployeeResponse ToResponse(EmployeeDetails employee) => new(
        employee.Id,
        employee.FullName,
        employee.Role.ToString(),
        employee.Specialization,
        employee.Email,
        employee.IsActive);
}
