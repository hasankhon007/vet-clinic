using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using VetClinic.Domain.Appointments;
using VetClinic.Domain.Owners;
using VetClinic.Domain.Pets;
using VetClinic.Domain.Users;
using VetClinic.Infrastructure.Persistence;
using VetClinic.Infrastructure.Persistence.Seeding;
using VetClinic.WebApi.Endpoints;
using static VetClinic.Domain.Appointments.AppointmentStatus;

namespace VetClinic.IntegrationTests;

/// <summary>What a pet owner reads (AC-12). Every test has its own owners, pets and appointments.</summary>
public class PetOwnerReadApiTests(ApiFixture api, FixedTimeApi fixedTime) : IClassFixture<FixedTimeApi>
{
    private static readonly DateTimeOffset Slot = FixedTimeApi.Now.AddHours(25);

    /// <summary>The routes a pet owner may call, all of them with GET.</summary>
    private static readonly string[] OwnerReads =
    [
        "/api/appointments/",
        "/api/appointments/{id:guid}",
        "/api/auth/me",
        "/api/owners/",
        "/api/owners/{id:guid}",
        "/api/pets/",
        "/api/pets/{id:guid}",
        "/api/pets/{id:guid}/history",
    ];

    /// <summary>Of the medication of each visit. No response to a pet owner has this number.</summary>
    private const decimal PurchasePrice = 7.77m;

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    // AC-12: prescriptions and payments are read in the appointment, which has no list of its own.
    [Fact]
    public async Task Owner_sees_only_their_own_profile_pets_appointments_prescriptions_and_payments()
    {
        var own = await ClientWithVisitAsync();
        var other = await ClientWithVisitAsync();
        using var client = own.Client;
        using var administrator = await fixedTime.CreateClientAsync(Role.Administrator);
        var stored = await StoredAsync(administrator, own);

        var profile = await client.GetFromJsonAsync<OwnerResponse>($"/api/owners/{own.OwnerId}", Cancellation);
        var owners = await client.GetFromJsonAsync<List<OwnerResponse>>("/api/owners", Cancellation);
        var pet = await client.GetFromJsonAsync<PetResponse>($"/api/pets/{own.PetId}", Cancellation);
        var pets = await client.GetFromJsonAsync<List<PetResponse>>("/api/pets", Cancellation);
        var history = await client.GetFromJsonAsync<PetHistoryResponse>(
            $"/api/pets/{own.PetId}/history", Cancellation);
        var appointments = await client.GetFromJsonAsync<AppointmentListResponse>("/api/appointments", Cancellation);
        var appointment = await client.GetFromJsonAsync<AppointmentResponse>(
            $"/api/appointments/{own.AppointmentId}", Cancellation);

        Assert.Equal(own.OwnerId, profile!.Id);
        Assert.Equal(profile, Assert.Single(owners!));
        Assert.Equal(own.PetId, pet!.Id);
        Assert.Equal(pet, Assert.Single(pets!));
        Assert.Equal(own.AppointmentId, Assert.Single(history!.Appointments).Id);
        Assert.Equal(own.AppointmentId, Assert.Single(history.Weights).AppointmentId);
        Assert.Equal(own.AppointmentId, Assert.Single(history.Vaccinations).AppointmentId);
        Assert.Equal(1, appointments!.TotalCount);
        Assert.Equal(own.AppointmentId, Assert.Single(appointments.Items).Id);
        Assert.Equal("Otitis", appointment!.Diagnosis);
        // The ones that staff see on this appointment, which are not those of the other owner.
        Assert.Equal(Assert.Single(stored.Appointment.Prescriptions), Assert.Single(appointment.Prescriptions));
        Assert.Equal(Assert.Single(stored.Appointment.Payments), Assert.Single(appointment.Payments));
        var others = await StoredAsync(administrator, other);
        Assert.NotEqual(others.Appointment.Prescriptions[0].Id, appointment.Prescriptions[0].Id);
        Assert.NotEqual(others.Appointment.Payments[0].Id, appointment.Payments[0].Id);
        Assert.Empty(appointment.AvailableTransitions);
        Assert.False(appointment.CanBeRescheduled);
        Assert.False(appointment.CanEditMedicalRecord);
        Assert.False(appointment.CanRecordPayment);
    }

    // BR-19: every owner read that takes an ID.
    [Fact]
    public async Task Another_owners_record_returns_the_same_404_as_an_unknown_id()
    {
        var own = await ClientWithVisitAsync();
        var other = await ClientWithVisitAsync();
        using var client = own.Client;
        var routes = OwnerReads.Where(route => route.Contains("{id:guid}", StringComparison.Ordinal)).ToList();

        Assert.Equal(4, routes.Count);
        foreach (var route in routes)
        {
            await AssertSameNotFoundAsync(
                client, PathTo(route, other), route.Replace("{id:guid}", Guid.NewGuid().ToString()));
        }
    }

    [Fact]
    public async Task Filters_that_name_records_of_another_owner_return_nothing()
    {
        var own = await ClientWithVisitAsync();
        var other = await ClientWithVisitAsync();
        using var client = own.Client;
        using var administrator = await fixedTime.CreateClientAsync(Role.Administrator);
        var otherOwner = await administrator.GetFromJsonAsync<OwnerResponse>(
            $"/api/owners/{other.OwnerId}", Cancellation);

        foreach (var query in new[]
        {
            $"petId={other.PetId}",
            $"veterinarianId={other.VeterinarianId}",
            $"petId={other.PetId}&status=Closed",
        })
        {
            var appointments = await client.GetFromJsonAsync<AppointmentListResponse>(
                $"/api/appointments?{query}", Cancellation);
            Assert.Empty(appointments!.Items);
            Assert.Equal(0, appointments.TotalCount);
        }

        foreach (var query in new[] { $"ownerId={other.OwnerId}", $"ownerId={other.OwnerId}&search=Rex" })
        {
            Assert.Empty((await client.GetFromJsonAsync<List<PetResponse>>($"/api/pets?{query}", Cancellation))!);
        }

        foreach (var search in new[] { otherOwner!.Phone, otherOwner.FullName })
        {
            Assert.Empty((await client.GetFromJsonAsync<List<OwnerResponse>>(
                $"/api/owners?search={Uri.EscapeDataString(search)}", Cancellation))!);
        }
    }

    // A14, BR-15
    [Fact]
    public async Task Owner_no_longer_reads_a_soft_deleted_pet_or_anything_of_it_while_staff_still_do()
    {
        var own = await ClientWithVisitAsync();
        using var client = own.Client;
        using var administrator = await fixedTime.CreateClientAsync(Role.Administrator);
        var deletion = await administrator.DeleteAsync($"/api/pets/{own.PetId}", Cancellation);
        Assert.Equal(HttpStatusCode.NoContent, deletion.StatusCode);

        await AssertSameNotFoundAsync(client, $"/api/pets/{own.PetId}", $"/api/pets/{Guid.NewGuid()}");
        await AssertSameNotFoundAsync(
            client, $"/api/pets/{own.PetId}/history", $"/api/pets/{Guid.NewGuid()}/history");
        // The prescriptions and payments are read through the appointment only.
        await AssertSameNotFoundAsync(
            client, $"/api/appointments/{own.AppointmentId}", $"/api/appointments/{Guid.NewGuid()}");
        foreach (var query in new[] { "", "?search=Rex", $"?ownerId={own.OwnerId}" })
        {
            Assert.Empty((await client.GetFromJsonAsync<List<PetResponse>>($"/api/pets{query}", Cancellation))!);
        }

        foreach (var query in new[] { "", $"?petId={own.PetId}", "?status=Closed" })
        {
            var appointments = await client.GetFromJsonAsync<AppointmentListResponse>(
                $"/api/appointments{query}", Cancellation);
            Assert.Empty(appointments!.Items);
            Assert.Equal(0, appointments.TotalCount);
        }

        var forStaff = await administrator.GetFromJsonAsync<AppointmentResponse>(
            $"/api/appointments/{own.AppointmentId}", Cancellation);
        Assert.Single(forStaff!.Prescriptions);
        Assert.Single(forStaff.Payments);
    }

    [Fact]
    public async Task Account_without_an_owner_record_reads_nothing()
    {
        var other = await ClientWithVisitAsync();
        var user = await api.CreateUserAsync(Role.PetOwner);
        using var client = await fixedTime.CreateClientAsync(user.Email);

        Assert.Empty((await client.GetFromJsonAsync<List<OwnerResponse>>("/api/owners", Cancellation))!);
        Assert.Empty((await client.GetFromJsonAsync<List<PetResponse>>("/api/pets", Cancellation))!);
        Assert.Empty((await client.GetFromJsonAsync<AppointmentListResponse>(
            "/api/appointments", Cancellation))!.Items);
        await AssertSameNotFoundAsync(client, $"/api/pets/{other.PetId}", $"/api/pets/{Guid.NewGuid()}");
        await AssertSameNotFoundAsync(
            client, $"/api/appointments/{other.AppointmentId}", $"/api/appointments/{Guid.NewGuid()}");
    }

    // BR-18: every write gets a request that staff could send, so that only the role stands in its way.
    [Fact]
    public async Task Pet_owner_cannot_create_change_or_delete_anything()
    {
        var own = await ClientWithVisitAsync();
        using var client = own.Client;
        using var administrator = await fixedTime.CreateClientAsync(Role.Administrator);
        var before = await StoredAsync(administrator, own);
        var lineItemId = before.Appointment.LineItems[0].Id;
        var prescriptionId = before.Appointment.Prescriptions[0].Id;
        var marker = Guid.NewGuid().ToString("N")[..16];
        var phone = $"+1{Random.Shared.NextInt64(1_000_000_000, 10_000_000_000)}";
        var email = $"{marker}@test.local";
        var pet = new CreatePetRequest(own.OwnerId, marker, "Dog", "Beagle", "Male", "2020-05-17", "Brown", null);
        var booking = new BookAppointmentRequest(
            own.PetId, own.VeterinarianId, Slot.AddDays(3).ToString("O", CultureInfo.InvariantCulture), 30, marker);
        var service = new ServiceRequest(marker, marker, "Examination", 30, 1m);
        var medication = new MedicationRequest(marker, marker, "Tablet", 1m, 2m);
        var writes = new Dictionary<(string Method, string Route), (Guid Id, object? Body)>
        {
            [("POST", "/api/owners/")] = (default, new OwnerRequest(marker, phone, null)),
            [("PUT", "/api/owners/{id:guid}")] = (own.OwnerId, new OwnerRequest(marker, phone, null)),
            [("DELETE", "/api/owners/{id:guid}")] = (own.OwnerId, null),
            [("POST", "/api/owners/{id:guid}/login")] =
                (own.OwnerId, new CreateOwnerLoginRequest(email, api.Password)),
            [("POST", "/api/pets/")] = (default, pet),
            [("PUT", "/api/pets/{id:guid}")] = (own.PetId, new UpdatePetRequest(
                marker, "Dog", "Beagle", "Male", "2020-05-17", "Brown", null)),
            [("DELETE", "/api/pets/{id:guid}")] = (own.PetId, null),
            [("POST", "/api/employees/")] =
                (default, new CreateEmployeeRequest(marker, "Veterinarian", null, email, api.Password)),
            [("PUT", "/api/employees/{id:guid}")] = (own.VeterinarianId, new UpdateEmployeeRequest(marker, null)),
            [("POST", "/api/employees/{id:guid}/deactivate")] = (own.VeterinarianId, null),
            [("POST", "/api/services/")] = (default, service),
            [("PUT", "/api/services/{id:guid}")] = (own.ServiceId, service),
            [("POST", "/api/services/{id:guid}/activate")] = (own.ServiceId, null),
            [("POST", "/api/services/{id:guid}/deactivate")] = (own.ServiceId, null),
            [("POST", "/api/medications/")] = (default, medication),
            [("PUT", "/api/medications/{id:guid}")] = (own.MedicationId, medication),
            [("POST", "/api/medications/{id:guid}/activate")] = (own.MedicationId, null),
            [("POST", "/api/medications/{id:guid}/deactivate")] = (own.MedicationId, null),
            [("POST", "/api/appointments/")] = (default, booking),
            [("PUT", "/api/appointments/{id:guid}")] = (own.AppointmentId, new RescheduleAppointmentRequest(
                booking.VeterinarianId, booking.StartTime, 45, marker)),
            [("POST", "/api/appointments/{id:guid}/transitions")] =
                (own.AppointmentId, new TransitionRequest("Ready", marker)),
            [("PUT", "/api/appointments/{id:guid}/medical-record")] =
                (own.AppointmentId, new MedicalRecordRequest(1m, marker, marker, marker)),
            [("POST", "/api/appointments/{id:guid}/line-items/")] =
                (own.AppointmentId, new AddLineItemRequest(own.ServiceId, null, 1m)),
            [("PUT", "/api/appointments/{id:guid}/line-items/{lineItemId:guid}")] =
                (own.AppointmentId, new ChangeLineItemRequest(9m)),
            [("DELETE", "/api/appointments/{id:guid}/line-items/{lineItemId:guid}")] = (own.AppointmentId, null),
            [("POST", "/api/appointments/{id:guid}/prescriptions/")] =
                (own.AppointmentId, new AddPrescriptionRequest(own.MedicationId, marker, marker, 1)),
            [("PUT", "/api/appointments/{id:guid}/prescriptions/{prescriptionId:guid}")] =
                (own.AppointmentId, new ChangePrescriptionRequest(marker, marker, 1)),
            [("DELETE", "/api/appointments/{id:guid}/prescriptions/{prescriptionId:guid}")] = (own.AppointmentId, null),
            [("POST", "/api/appointments/{id:guid}/payments")] = (own.AppointmentId, new RecordPaymentRequest(1m)),
        };
        // A new write endpoint fails here until it is added above.
        Assert.Equal(
            MappedCalls().Where(call => call.Method != "GET").Order(), writes.Keys.Order());

        foreach (var ((method, route), (id, body)) in writes)
        {
            var path = route.Replace("{id:guid}", id.ToString())
                .Replace("{lineItemId:guid}", lineItemId.ToString())
                .Replace("{prescriptionId:guid}", prescriptionId.ToString());
            using var request = new HttpRequestMessage(new HttpMethod(method), path);
            request.Content = body is null ? null : JsonContent.Create(body, body.GetType());
            using var response = await client.SendAsync(request, Cancellation);
            Assert.True(response.StatusCode == HttpStatusCode.Forbidden, $"{method} {route}: {response.StatusCode}");
        }

        var after = await StoredAsync(administrator, own);
        Assert.Equal(before.Json, after.Json);
        await using var scope = api.Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.False(await dbContext.Owners.AnyAsync(record => record.Phone == phone, Cancellation));
        Assert.False(await dbContext.Users.AnyAsync(record => record.Email == email, Cancellation));
        Assert.False(await dbContext.Pets.AnyAsync(record => record.Name == marker, Cancellation));
        Assert.False(await dbContext.Appointments.AnyAsync(record => record.Complaint == marker, Cancellation));
        Assert.False(await dbContext.Services.AnyAsync(record => record.Name == marker, Cancellation));
        Assert.False(await dbContext.Medications.AnyAsync(record => record.Name == marker, Cancellation));
    }

    // BR-18
    [Fact]
    public async Task Pet_owner_cannot_use_staff_endpoints_the_audit_log_or_the_price_lists()
    {
        var own = await ClientWithVisitAsync();
        using var client = own.Client;
        var reads = new Dictionary<string, Guid>
        {
            ["/api/appointments/{id:guid}/audit"] = own.AppointmentId,
            ["/api/employees/"] = default,
            ["/api/employees/{id:guid}"] = own.VeterinarianId,
            ["/api/veterinarians"] = default,
            ["/api/services/"] = default,
            ["/api/services/{id:guid}"] = own.ServiceId,
            ["/api/medications/"] = default,
            ["/api/medications/{id:guid}"] = own.MedicationId,
        };
        // Every read is either one of these or one of the owner reads. The writes are in the test above.
        Assert.Equal(
            MappedCalls().Where(call => call.Method == "GET").Select(call => call.Route).Except(OwnerReads).Order(),
            reads.Keys.Order());

        foreach (var (route, id) in reads)
        {
            using var response = await client.GetAsync(route.Replace("{id:guid}", id.ToString()), Cancellation);
            Assert.True(response.StatusCode == HttpStatusCode.Forbidden, $"{route}: {response.StatusCode}");
        }
    }

    // A new field fails this test, so that someone decides whether an owner may see it. Purchase prices, records of
    // other owners and audit data are not among these. See PROGRESS.md for the staff names and IDs.
    [Fact]
    public async Task Responses_to_a_pet_owner_have_only_the_reviewed_fields_and_nothing_of_another_owner()
    {
        var own = await ClientWithVisitAsync();
        var other = await ClientWithVisitAsync();
        using var client = own.Client;
        using var administrator = await fixedTime.CreateClientAsync(Role.Administrator);
        var others = await StoredAsync(administrator, other);
        string[] appointment =
        [
            "administratorId", "administratorName", "availableTransitions", "canBeRescheduled",
            "canEditMedicalRecord", "complaint", "durationMinutes", "endTime", "id", "petId", "petName", "startTime",
            "status", "veterinarianId", "veterinarianName", "weight",
        ];
        string[] pet =
        [
            "breed", "chipNumber", "coloring", "dateOfBirth", "id", "isDeleted", "name", "ownerId", "ownerName",
            "sex", "species",
        ];
        string[] owner = ["email", "fullName", "id", "isDeleted", "loginEmail", "phone"];
        var reviewed = new Dictionary<string, string[]>
        {
            ["/api/auth/me"] = ["email", "employeeId", "id", "role", "timeZone"],
            ["/api/owners"] = owner,
            [$"/api/owners/{own.OwnerId}"] = owner,
            ["/api/pets"] = pet,
            [$"/api/pets/{own.PetId}"] = pet,
            [$"/api/pets/{own.PetId}/history"] =
            [
                "appointments.diagnosis", "appointments.id", "appointments.startTime", "appointments.status",
                "appointments.veterinarianId", "appointments.veterinarianName", "vaccinations.appointmentId",
                "vaccinations.lineItemId", "vaccinations.name", "vaccinations.quantity", "vaccinations.startTime",
                "weights.appointmentId", "weights.startTime", "weights.weight",
            ],
            ["/api/appointments"] = [.. appointment.Select(field => $"items.{field}"), "page", "pageSize", "totalCount"],
            [$"/api/appointments/{own.AppointmentId}"] =
            [
                .. appointment,
                "anamnesis", "balance", "canRecordPayment", "diagnosis", "examinationNotes",
                "lineItems.amount", "lineItems.code", "lineItems.id", "lineItems.medicationId", "lineItems.name",
                "lineItems.performerId", "lineItems.performerName", "lineItems.quantity", "lineItems.serviceId",
                "lineItems.unitPrice", "payments.amount", "payments.date", "payments.id", "payments.recordedById",
                "payments.recordedByName", "prescriptions.dosage", "prescriptions.dosageForm",
                "prescriptions.durationDays", "prescriptions.frequency", "prescriptions.id",
                "prescriptions.medicationId", "prescriptions.medicationName", "total",
            ],
        };
        // What only the other owner's records hold.
        string[] foreign =
        [
            other.OwnerId.ToString(), other.PetId.ToString(), other.AppointmentId.ToString(),
            others.Owner.FullName, others.Owner.Phone, others.Owner.LoginEmail!,
            others.Appointment.Prescriptions[0].Id.ToString(), others.Appointment.Payments[0].Id.ToString(),
            others.Appointment.LineItems[0].Id.ToString(),
        ];
        Assert.Equal(OwnerReads.Length, reviewed.Count);

        foreach (var (path, expected) in reviewed)
        {
            var body = await client.GetStringAsync(path, Cancellation);
            var fields = new SortedSet<string>(StringComparer.Ordinal);
            var numbers = new List<decimal>();
            Collect(JsonNode.Parse(body), "", fields, numbers);

            Assert.Equal(expected.Order(StringComparer.Ordinal), fields);
            Assert.All(foreign, value => Assert.DoesNotContain(value, body));
            Assert.DoesNotContain(PurchasePrice, numbers);
        }

        // Sign-in is the one other call that answers a pet owner with data.
        var email = (await client.GetFromJsonAsync<CurrentUserResponse>("/api/auth/me", Cancellation))!.Email;
        var signIn = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest(email, api.Password), Cancellation);
        var token = JsonNode.Parse(await signIn.Content.ReadAsStringAsync(Cancellation))!.AsObject();
        Assert.Equal(["accessToken", "expiresAt"], token.Select(field => field.Key));
    }

    // BR-5: the flag says what this user may do, and the API agrees.
    [Theory]
    [InlineData(Role.Administrator, true, HttpStatusCode.OK)]
    [InlineData(Role.Veterinarian, false, HttpStatusCode.Forbidden)]
    [InlineData(Role.PetOwner, false, HttpStatusCode.Forbidden)]
    public async Task Rescheduling_is_offered_only_to_a_user_who_may_reschedule(
        Role role, bool offered, HttpStatusCode answer)
    {
        var own = await ClientWithVisitAsync();
        var veterinarianId = await api.CreateVeterinarianAsync();
        var scheduled = await api.CreateAppointmentAsync(Scheduled, veterinarianId, Slot.AddDays(1), petId: own.PetId);
        using var client = role == Role.PetOwner ? own.Client : await fixedTime.CreateClientAsync(role);

        var single = await client.GetFromJsonAsync<AppointmentResponse>($"/api/appointments/{scheduled}", Cancellation);
        var closed = await client.GetFromJsonAsync<AppointmentResponse>(
            $"/api/appointments/{own.AppointmentId}", Cancellation);
        var list = await client.GetFromJsonAsync<AppointmentListResponse>(
            $"/api/appointments?petId={own.PetId}", Cancellation);
        var reschedule = await client.PutAsJsonAsync(
            $"/api/appointments/{scheduled}",
            new RescheduleAppointmentRequest(
                veterinarianId, Slot.AddDays(2).ToString("O", CultureInfo.InvariantCulture), 30, "Limping"),
            Cancellation);

        Assert.Equal(offered, single!.CanBeRescheduled);
        Assert.False(closed!.CanBeRescheduled);
        Assert.Equal(offered, Assert.Single(list!.Items, item => item.Id == scheduled).CanBeRescheduled);
        Assert.False(Assert.Single(list.Items, item => item.Id == own.AppointmentId).CanBeRescheduled);
        Assert.Equal(answer, reschedule.StatusCode);
    }

    [Fact]
    public async Task Seeded_pet_owner_reads_the_seeded_pet_and_its_closed_appointment_but_not_the_second_owners_pet()
    {
        using var client = await fixedTime.CreateClientAsync(Role.PetOwner);
        using var administrator = await fixedTime.CreateClientAsync(Role.Administrator);

        var pets = await client.GetFromJsonAsync<List<PetResponse>>("/api/pets", Cancellation);
        var appointment = await client.GetFromJsonAsync<AppointmentResponse>(
            $"/api/appointments/{DevelopmentRecords.AppointmentId}", Cancellation);
        var audit = await administrator.GetFromJsonAsync<List<AuditEntryResponse>>(
            $"/api/appointments/{DevelopmentRecords.AppointmentId}/audit", Cancellation);

        Assert.Equal(DevelopmentRecords.PetId, Assert.Single(pets!).Id);
        Assert.Equal(DevelopmentRecords.PetId, appointment!.PetId);
        Assert.Equal("Closed", appointment.Status);
        Assert.Equal("Seeded Veterinarian", appointment.VeterinarianName);
        Assert.Equal("Healthy", appointment.Diagnosis);
        Assert.Single(appointment.LineItems);
        Assert.Single(appointment.Prescriptions);
        Assert.Equal(appointment.Total, Assert.Single(appointment.Payments).Amount);
        Assert.Equal(0m, appointment.Balance);
        Assert.Equal(
            ["Booked", "StatusChanged", "StatusChanged", "LineItemAdded", "StatusChanged", "PaymentRecorded",
                "StatusChanged", "StatusChanged"],
            audit!.Select(entry => entry.Action));
        Assert.Equal("Closed", audit![^1].NewValue);
        await AssertSameNotFoundAsync(
            client, $"/api/pets/{DevelopmentRecords.OtherPetId}", $"/api/pets/{Guid.NewGuid()}");
        var second = await administrator.GetAsync($"/api/pets/{DevelopmentRecords.OtherPetId}", Cancellation);
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
    }

    private static string PathTo(string route, Visit visit) => route.Replace(
        "{id:guid}",
        (route.StartsWith("/api/pets", StringComparison.Ordinal) ? visit.PetId
            : route.StartsWith("/api/owners", StringComparison.Ordinal) ? visit.OwnerId
            : visit.AppointmentId).ToString());

    private IEnumerable<(string Method, string Route)> MappedCalls() =>
        from endpoint in api.Factory.Services.GetRequiredService<EndpointDataSource>()
            .Endpoints.OfType<RouteEndpoint>()
        let route = "/" + endpoint.RoutePattern.RawText!.TrimStart('/')
        where route is not ("/api/health" or "/api/auth/login")
        from method in endpoint.Metadata.GetRequiredMetadata<IHttpMethodMetadata>().HttpMethods
        select (method, route);

    /// <summary>The field names of a response, with the path to them, and every number in it.</summary>
    private static void Collect(JsonNode? node, string path, ISet<string> fields, List<decimal> numbers)
    {
        switch (node)
        {
            case JsonObject record:
                foreach (var (name, value) in record)
                {
                    var field = path.Length == 0 ? name : $"{path}.{name}";
                    // A field that holds records is told by their fields.
                    if (value is not (JsonObject or JsonArray { Count: > 0 }))
                    {
                        fields.Add(field);
                    }

                    Collect(value, field, fields, numbers);
                }

                break;
            case JsonArray items:
                foreach (var item in items)
                {
                    Collect(item, path, fields, numbers);
                }

                break;
            case JsonValue value when value.GetValueKind() == JsonValueKind.Number:
                numbers.Add(value.GetValue<decimal>());
                break;
        }
    }

    /// <summary>The records of one owner as staff read them.</summary>
    private static async Task<Records> StoredAsync(HttpClient administrator, Visit visit)
    {
        var owner = (await administrator.GetFromJsonAsync<OwnerResponse>($"/api/owners/{visit.OwnerId}", Cancellation))!;
        var appointment = (await administrator.GetFromJsonAsync<AppointmentResponse>(
            $"/api/appointments/{visit.AppointmentId}", Cancellation))!;
        var json = new List<string>();
        foreach (var path in new[]
        {
            $"/api/owners/{visit.OwnerId}",
            $"/api/pets?ownerId={visit.OwnerId}",
            $"/api/appointments/{visit.AppointmentId}",
            $"/api/appointments/{visit.AppointmentId}/audit",
            $"/api/employees/{visit.VeterinarianId}",
            $"/api/services/{visit.ServiceId}",
            $"/api/medications/{visit.MedicationId}",
        })
        {
            json.Add(await administrator.GetStringAsync(path, Cancellation));
        }

        return new Records(owner, appointment, string.Join('\n', json));
    }

    /// <summary>The answer for a hidden record and for a missing one must not differ.</summary>
    private static async Task AssertSameNotFoundAsync(HttpClient client, string hidden, string missing)
    {
        Assert.Equal(await ProblemAsync(missing), await ProblemAsync(hidden));

        async Task<string> ProblemAsync(string path)
        {
            using var response = await client.GetAsync(path, Cancellation);
            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
            Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
            var body = JsonNode.Parse(await response.Content.ReadAsStringAsync(Cancellation))!.AsObject();
            // Differs between any two requests.
            body.Remove("traceId");
            return body.ToJsonString();
        }
    }

    /// <summary>A new owner with a login, a pet and a closed, paid appointment with a prescription.</summary>
    private async Task<Visit> ClientWithVisitAsync()
    {
        var user = await api.CreateUserAsync(Role.PetOwner);
        var veterinarianUser = await api.CreateUserAsync(Role.Veterinarian);
        var veterinarian = await fixedTime.CreateClientAsync(veterinarianUser.Email);
        var veterinarianId = (await veterinarian.GetFromJsonAsync<CurrentUserResponse>(
            "/api/auth/me", Cancellation))!.EmployeeId!.Value;
        Guid ownerId;
        Guid petId;
        await using (var scope = api.Factory.Services.CreateAsyncScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var phone = $"+1{Random.Shared.NextInt64(1_000_000_000, 10_000_000_000)}";
            var owner = new Owner($"Owner {phone}", phone);
            owner.LinkLogin(await dbContext.Users.SingleAsync(account => account.Id == user.Id, Cancellation));
            var pet = new Pet(
                owner.Id, "Rex", Species.Dog, "Beagle", Sex.Male, new DateOnly(2020, 5, 17), "Brown",
                today: new DateOnly(2026, 1, 1));
            dbContext.Owners.Add(owner);
            dbContext.Pets.Add(pet);
            await dbContext.SaveChangesAsync(Cancellation);
            (ownerId, petId) = (owner.Id, pet.Id);
        }

        var id = await api.CreateAppointmentAsync(InProgress, veterinarianId, Slot, petId: petId);
        using var administrator = await fixedTime.CreateClientAsync(Role.Administrator);
        var code = Guid.NewGuid().ToString("N")[..16];
        var service = await PostAsync<ServiceResponse>(
            administrator, "/api/services", new ServiceRequest(code, $"Service {code}", "Vaccination", 30, 10m));
        var medication = await PostAsync<MedicationResponse>(
            administrator, "/api/medications", new MedicationRequest(code, $"Medication {code}", "Tablet", PurchasePrice, 2m));
        var recorded = await veterinarian.PutAsJsonAsync(
            $"/api/appointments/{id}/medical-record",
            new MedicalRecordRequest(4.5m, null, null, "Otitis"),
            Cancellation);
        recorded.EnsureSuccessStatusCode();
        await PostAsync<AppointmentResponse>(
            veterinarian, $"/api/appointments/{id}/line-items", new AddLineItemRequest(service.Id, null, 1m));
        await PostAsync<AppointmentResponse>(
            veterinarian, $"/api/appointments/{id}/line-items", new AddLineItemRequest(null, medication.Id, 1m));
        await PostAsync<AppointmentResponse>(
            veterinarian,
            $"/api/appointments/{id}/prescriptions",
            new AddPrescriptionRequest(medication.Id, "1 tablet", "Twice a day", 5));
        await MoveAsync(veterinarian, id, Ready);
        await PostAsync<AppointmentResponse>(
            administrator, $"/api/appointments/{id}/payments", new RecordPaymentRequest(12m));
        await MoveAsync(administrator, id, Paid);
        await MoveAsync(administrator, id, Closed);
        veterinarian.Dispose();

        return new Visit(
            await fixedTime.CreateClientAsync(user.Email),
            ownerId,
            petId,
            id,
            veterinarianId,
            service.Id,
            medication.Id);
    }

    private static Task<AppointmentResponse> MoveAsync(HttpClient client, Guid id, AppointmentStatus to) =>
        PostAsync<AppointmentResponse>(
            client, $"/api/appointments/{id}/transitions", new TransitionRequest(to.ToString(), null));

    private static async Task<TResponse> PostAsync<TResponse>(HttpClient client, string path, object request)
    {
        var response = await client.PostAsJsonAsync(path, request, Cancellation);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<TResponse>(Cancellation))!;
    }

    private sealed record Visit(
        HttpClient Client,
        Guid OwnerId,
        Guid PetId,
        Guid AppointmentId,
        Guid VeterinarianId,
        Guid ServiceId,
        Guid MedicationId);

    private sealed record Records(OwnerResponse Owner, AppointmentResponse Appointment, string Json);
}
