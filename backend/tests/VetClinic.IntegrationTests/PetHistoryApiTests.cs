using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using VetClinic.Domain.Appointments;
using VetClinic.Domain.Catalog;
using VetClinic.Domain.Users;
using VetClinic.Infrastructure.Persistence;
using VetClinic.WebApi.Endpoints;
using static VetClinic.Domain.Appointments.AppointmentStatus;

namespace VetClinic.IntegrationTests;

/// <summary>The history on the pet card (BR-7). Every test has its own pet, veterinarian and price list items.</summary>
public class PetHistoryApiTests(ApiFixture api, FixedTimeApi fixedTime) : IClassFixture<FixedTimeApi>
{
    private static readonly DateTimeOffset Slot = FixedTimeApi.Now.AddHours(25);

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData(Role.Administrator)]
    [InlineData(Role.Veterinarian)]
    public async Task Appointments_of_the_pet_alone_are_listed_latest_first_with_veterinarian_status_and_diagnosis(
        Role role)
    {
        var (veterinarian, veterinarianId) = await VeterinarianAsync();
        var petId = (await api.CreatePetAsync()).Id;
        var older = await api.CreateAppointmentAsync(InProgress, veterinarianId, Slot.AddDays(-9), petId: petId);
        await RecordAsync(veterinarian, older, weight: null, "Otitis");
        var newer = await api.CreateAppointmentAsync(Cancelled, veterinarianId, Slot, petId: petId);
        await api.CreateAppointmentAsync(Closed, veterinarianId, Slot.AddHours(1));
        using var reader = await SignedInAsync(role);

        var history = await HistoryAsync(reader, petId);

        Assert.Equal(
            [
                (newer, Slot, veterinarianId, "Test Employee", "Cancelled", null),
                (older, Slot.AddDays(-9), veterinarianId, "Test Employee", "InProgress", (string?)"Otitis"),
            ],
            history.Appointments.Select(appointment => (
                appointment.Id,
                appointment.StartTime,
                appointment.VeterinarianId,
                appointment.VeterinarianName,
                appointment.Status,
                appointment.Diagnosis)));
    }

    // BR-7
    [Fact]
    public async Task Weight_history_holds_the_recorded_weights_in_date_order()
    {
        var (veterinarian, veterinarianId) = await VeterinarianAsync();
        var petId = (await api.CreatePetAsync()).Id;
        // Stored out of date order. The one without a weight is left out.
        var middle = await api.CreateAppointmentAsync(InProgress, veterinarianId, Slot.AddDays(-5), petId: petId);
        var latest = await api.CreateAppointmentAsync(InProgress, veterinarianId, Slot, petId: petId);
        var earliest = await api.CreateAppointmentAsync(InProgress, veterinarianId, Slot.AddDays(-30), petId: petId);
        await api.CreateAppointmentAsync(Closed, veterinarianId, Slot.AddDays(-20), petId: petId);
        await RecordAsync(veterinarian, middle, 4.5m, null);
        await RecordAsync(veterinarian, latest, 5.125m, null);
        await RecordAsync(veterinarian, earliest, 3.25m, null);

        var history = await HistoryAsync(veterinarian, petId);

        Assert.Equal(
            [(earliest, Slot.AddDays(-30), 3.25m), (middle, Slot.AddDays(-5), 4.5m), (latest, Slot, 5.125m)],
            history.Weights.Select(weight => (weight.AppointmentId, weight.StartTime, weight.Weight)));
    }

    // BR-7
    [Fact]
    public async Task Only_line_items_of_vaccination_services_are_listed_as_vaccinations_latest_first()
    {
        var (veterinarian, veterinarianId) = await VeterinarianAsync();
        using var administrator = await SignedInAsync(Role.Administrator);
        var petId = (await api.CreatePetAsync()).Id;
        var older = await api.CreateAppointmentAsync(InProgress, veterinarianId, Slot.AddDays(-7), petId: petId);
        var newer = await api.CreateAppointmentAsync(InProgress, veterinarianId, Slot, petId: petId);
        var rabies = await ServiceAsync(administrator, ServiceCategory.Vaccination);
        foreach (var category in Enum.GetValues<ServiceCategory>())
        {
            var service = category == ServiceCategory.Vaccination ? rabies : await ServiceAsync(administrator, category);
            await AddAsync(veterinarian, older, new AddLineItemRequest(service.Id, null, 1m));
        }

        await AddAsync(veterinarian, older, new AddLineItemRequest(null, await MedicationIdAsync(administrator), 1m));
        await AddAsync(veterinarian, newer, new AddLineItemRequest(rabies.Id, null, 2m));
        // BR-9: the history keeps the name the item was added with.
        var renamed = await administrator.PutAsJsonAsync(
            $"/api/services/{rabies.Id}",
            new ServiceRequest(rabies.Code, "Renamed", "Vaccination", 30, 10m),
            Cancellation);
        renamed.EnsureSuccessStatusCode();

        var history = await HistoryAsync(veterinarian, petId);

        Assert.Equal(
            [(newer, Slot, rabies.Name, 2m), (older, Slot.AddDays(-7), rabies.Name, 1m)],
            history.Vaccinations.Select(vaccination => (
                vaccination.AppointmentId, vaccination.StartTime, vaccination.Name, vaccination.Quantity)));
    }

    [Fact]
    public async Task Cancelled_appointment_contributes_no_weight_and_no_vaccination()
    {
        var (veterinarian, veterinarianId) = await VeterinarianAsync();
        using var administrator = await SignedInAsync(Role.Administrator);
        var petId = (await api.CreatePetAsync()).Id;
        var id = await api.CreateAppointmentAsync(InProgress, veterinarianId, Slot, petId: petId);
        await RecordAsync(veterinarian, id, 4.5m, null);
        var service = await ServiceAsync(administrator, ServiceCategory.Vaccination);
        await AddAsync(veterinarian, id, new AddLineItemRequest(service.Id, null, 1m));
        // Line items keep an appointment from reaching Cancelled through transitions, so the status is set directly.
        await using (var scope = api.Factory.Services.CreateAsyncScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var stored = (await dbContext.Appointments.FindAsync([id], Cancellation))!;
            dbContext.Entry(stored).Property(appointment => appointment.Status).CurrentValue = Cancelled;
            await dbContext.SaveChangesAsync(Cancellation);
        }

        var history = await HistoryAsync(administrator, petId);

        Assert.Equal(id, Assert.Single(history.Appointments).Id);
        Assert.Empty(history.Weights);
        Assert.Empty(history.Vaccinations);
    }

    // BR-7
    [Fact]
    public async Task Weight_of_an_appointment_rolled_back_with_R2_and_cancelled_with_T9_leaves_the_history()
    {
        var (veterinarian, veterinarianId) = await VeterinarianAsync();
        using var administrator = await SignedInAsync(Role.Administrator);
        var petId = (await api.CreatePetAsync()).Id;
        var id = await api.CreateAppointmentAsync(InProgress, veterinarianId, Slot, petId: petId);
        await RecordAsync(veterinarian, id, 4.5m, null);
        var before = await HistoryAsync(administrator, petId);

        await MoveAsync(administrator, id, CheckedIn, "Started by mistake");
        await MoveAsync(administrator, id, Cancelled, "The owner left");

        Assert.Equal(4.5m, Assert.Single(before.Weights).Weight);
        var after = await HistoryAsync(administrator, petId);
        Assert.Empty(after.Weights);
        Assert.Equal("Cancelled", Assert.Single(after.Appointments).Status);
    }

    // AC-13, BR-15
    [Theory]
    [InlineData(Role.Administrator)]
    [InlineData(Role.Veterinarian)]
    public async Task Staff_get_the_history_of_a_soft_deleted_pet(Role role)
    {
        var (veterinarian, veterinarianId) = await VeterinarianAsync();
        using var administrator = await SignedInAsync(Role.Administrator);
        var petId = (await api.CreatePetAsync()).Id;
        var id = await api.CreateAppointmentAsync(InProgress, veterinarianId, Slot, petId: petId);
        await RecordAsync(veterinarian, id, 4.5m, "Otitis");
        var service = await ServiceAsync(administrator, ServiceCategory.Vaccination);
        await AddAsync(veterinarian, id, new AddLineItemRequest(service.Id, null, 1m));
        await MoveAsync(veterinarian, id, Ready);
        var payment = await administrator.PostAsJsonAsync(
            $"/api/appointments/{id}/payments", new RecordPaymentRequest(10m), Cancellation);
        payment.EnsureSuccessStatusCode();
        await MoveAsync(administrator, id, Paid);
        await MoveAsync(administrator, id, Closed);
        var deletion = await administrator.DeleteAsync($"/api/pets/{petId}", Cancellation);
        Assert.Equal(HttpStatusCode.NoContent, deletion.StatusCode);
        using var reader = await SignedInAsync(role);

        var history = await HistoryAsync(reader, petId);

        Assert.Equal("Otitis", Assert.Single(history.Appointments).Diagnosis);
        Assert.Equal(4.5m, Assert.Single(history.Weights).Weight);
        Assert.Equal(service.Name, Assert.Single(history.Vaccinations).Name);
    }

    [Fact]
    public async Task Pet_without_appointments_has_an_empty_history()
    {
        using var administrator = await SignedInAsync(Role.Administrator);
        var petId = (await api.CreatePetAsync()).Id;

        var history = await HistoryAsync(administrator, petId);

        Assert.Empty(history.Appointments);
        Assert.Empty(history.Weights);
        Assert.Empty(history.Vaccinations);
    }

    [Fact]
    public async Task Unknown_pet_returns_404()
    {
        using var administrator = await SignedInAsync(Role.Administrator);

        var response = await administrator.GetAsync($"/api/pets/{Guid.NewGuid()}/history", Cancellation);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    // BR-18: owners get their own history only from increment 19 on.
    [Theory]
    [InlineData(null, HttpStatusCode.Unauthorized)]
    [InlineData(Role.PetOwner, HttpStatusCode.Forbidden)]
    public async Task History_is_read_by_staff_only(Role? role, HttpStatusCode expected)
    {
        using var client = role is { } signedIn ? await SignedInAsync(signedIn) : fixedTime.CreateClient();
        var petId = (await api.CreatePetAsync()).Id;

        var response = await client.GetAsync($"/api/pets/{petId}/history", Cancellation);

        Assert.Equal(expected, response.StatusCode);
    }

    private static async Task<PetHistoryResponse> HistoryAsync(HttpClient client, Guid petId) =>
        (await client.GetFromJsonAsync<PetHistoryResponse>($"/api/pets/{petId}/history", Cancellation))!;

    private static async Task RecordAsync(HttpClient assigned, Guid id, decimal? weight, string? diagnosis)
    {
        var response = await assigned.PutAsJsonAsync(
            $"/api/appointments/{id}/medical-record",
            new MedicalRecordRequest(weight, null, null, diagnosis),
            Cancellation);
        response.EnsureSuccessStatusCode();
    }

    private static async Task AddAsync(HttpClient assigned, Guid id, AddLineItemRequest request)
    {
        var response = await assigned.PostAsJsonAsync($"/api/appointments/{id}/line-items", request, Cancellation);
        response.EnsureSuccessStatusCode();
    }

    private static async Task MoveAsync(HttpClient client, Guid id, AppointmentStatus to, string? reason = null)
    {
        var response = await client.PostAsJsonAsync(
            $"/api/appointments/{id}/transitions", new TransitionRequest(to.ToString(), reason), Cancellation);
        response.EnsureSuccessStatusCode();
    }

    private static async Task<ServiceResponse> ServiceAsync(HttpClient administrator, ServiceCategory category)
    {
        var code = Guid.NewGuid().ToString("N")[..16];
        var response = await administrator.PostAsJsonAsync(
            "/api/services", new ServiceRequest(code, $"Service {code}", category.ToString(), 30, 10m), Cancellation);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<ServiceResponse>(Cancellation))!;
    }

    private static async Task<Guid> MedicationIdAsync(HttpClient administrator)
    {
        var sku = Guid.NewGuid().ToString("N")[..16];
        var response = await administrator.PostAsJsonAsync(
            "/api/medications", new MedicationRequest(sku, $"Vaccine {sku}", "Ampoule", 1m, 2m), Cancellation);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<MedicationResponse>(Cancellation))!.Id;
    }

    private Task<HttpClient> SignedInAsync(Role role) =>
        fixedTime.CreateClientAsync(role);

    private async Task<(HttpClient Client, Guid EmployeeId)> VeterinarianAsync()
    {
        var user = await api.CreateUserAsync(Role.Veterinarian);
        var client = await fixedTime.CreateClientAsync(user.Email);
        var me = (await client.GetFromJsonAsync<CurrentUserResponse>("/api/auth/me", Cancellation))!;
        return (client, me.EmployeeId!.Value);
    }
}
