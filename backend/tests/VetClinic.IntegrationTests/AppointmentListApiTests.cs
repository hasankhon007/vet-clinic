using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using VetClinic.Domain.Appointments;
using VetClinic.Domain.Users;
using VetClinic.WebApi.Endpoints;

namespace VetClinic.IntegrationTests;

/// <summary>
/// The list of appointments (AC-11). The database is shared, so every test filters by its own veterinarian or pet.
/// </summary>
public class AppointmentListApiTests(ApiFixture api)
{
    private static readonly DateTimeOffset Slot = new(2031, 3, 10, 6, 0, 0, TimeSpan.Zero);

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task List_has_the_fields_of_each_appointment_ordered_by_start()
    {
        using var admin = await api.CreateClientAsync(Role.Administrator);
        var veterinarian = await api.CreateVeterinarianAsync();
        var later = await CreateAsync(AppointmentStatus.Scheduled, veterinarian, Slot.AddDays(1));
        var earlier = await CreateAsync(AppointmentStatus.Closed, veterinarian, Slot);

        var list = await ListAsync(admin, $"veterinarianId={veterinarian}");

        Assert.Equal([earlier, later], Ids(list));
        Assert.Equal((1, 20, 2), (list.Page, list.PageSize, list.TotalCount));
        var single = await admin.GetFromJsonAsync<AppointmentResponse>($"/api/appointments/{earlier}", Cancellation);
        AppointmentAssert.SameInList(single!, list.Items[0]);
        Assert.False(list.Items[0].CanBeRescheduled);
        Assert.True(list.Items[1].CanBeRescheduled);
    }

    [Fact]
    public async Task Status_filter_returns_only_that_status()
    {
        using var admin = await api.CreateClientAsync(Role.Administrator);
        var veterinarian = await api.CreateVeterinarianAsync();
        await CreateAsync(AppointmentStatus.Scheduled, veterinarian, Slot);
        var checkedIn = await CreateAsync(AppointmentStatus.CheckedIn, veterinarian, Slot.AddHours(1));

        // Without the veterinarian too, where appointments of other tests are in the list.
        var all = await ListAsync(admin, "status=CheckedIn&pageSize=100");
        var own = await ListAsync(admin, $"status=CheckedIn&veterinarianId={veterinarian}");

        Assert.All(all.Items, item => Assert.Equal("CheckedIn", item.Status));
        Assert.Equal([checkedIn], Ids(own));
    }

    [Fact]
    public async Task Veterinarian_filter_returns_only_their_appointments()
    {
        using var admin = await api.CreateClientAsync(Role.Administrator);
        var veterinarian = await api.CreateVeterinarianAsync();
        var other = await api.CreateVeterinarianAsync();
        var own = await CreateAsync(AppointmentStatus.Scheduled, veterinarian, Slot);
        await CreateAsync(AppointmentStatus.Scheduled, other, Slot);

        var list = await ListAsync(admin, $"veterinarianId={veterinarian}");

        Assert.Equal([own], Ids(list));
        Assert.Equal(1, list.TotalCount);
    }

    [Fact]
    public async Task Pet_filter_returns_only_the_appointments_of_the_pet()
    {
        using var admin = await api.CreateClientAsync(Role.Administrator);
        var veterinarian = await api.CreateVeterinarianAsync();
        var own = await CreateAsync(AppointmentStatus.Scheduled, veterinarian, Slot);
        await CreateAsync(AppointmentStatus.Scheduled, veterinarian, Slot.AddHours(1));
        var pet = (await admin.GetFromJsonAsync<AppointmentResponse>($"/api/appointments/{own}", Cancellation))!.PetId;

        var list = await ListAsync(admin, $"petId={pet}");

        Assert.Equal([own], Ids(list));
        Assert.Equal(1, list.TotalCount);
    }

    [Fact]
    public async Task Filters_are_combined()
    {
        using var admin = await api.CreateClientAsync(Role.Administrator);
        var veterinarian = await api.CreateVeterinarianAsync();
        var other = await api.CreateVeterinarianAsync();
        var match = await CreateAsync(AppointmentStatus.CheckedIn, veterinarian, Slot);
        await CreateAsync(AppointmentStatus.Scheduled, veterinarian, Slot.AddHours(1));
        await CreateAsync(AppointmentStatus.CheckedIn, veterinarian, Slot.AddDays(2));
        await CreateAsync(AppointmentStatus.CheckedIn, other, Slot);
        var pet = (await admin.GetFromJsonAsync<AppointmentResponse>($"/api/appointments/{match}", Cancellation))!.PetId;
        var filters = $"status=CheckedIn&from=2031-03-10&to=2031-03-10&veterinarianId={veterinarian}";

        var list = await ListAsync(admin, filters);
        var withPet = await ListAsync(admin, $"{filters}&petId={pet}");
        var withOtherStatus = await ListAsync(admin, $"status=Paid&petId={pet}");

        Assert.Equal([match], Ids(list));
        Assert.Equal([match], Ids(withPet));
        Assert.Empty(withOtherStatus.Items);
    }

    // A16: Tashkent is five hours ahead of UTC, so 10 March there runs from 19:00 on 9 March to 19:00 on 10 March.
    [Fact]
    public async Task Date_range_includes_both_dates_in_the_clinic_time_zone()
    {
        using var admin = await api.CreateClientAsync(Role.Administrator);
        var veterinarian = await api.CreateVeterinarianAsync();
        await CreateAsync(AppointmentStatus.Scheduled, veterinarian, Local("2031-03-09T23:59:00+05:00"), 1);
        var atFirstMidnight =
            await CreateAsync(AppointmentStatus.Scheduled, veterinarian, Local("2031-03-10T00:00:00+05:00"), 1);
        var atEndOfFirst =
            await CreateAsync(AppointmentStatus.Scheduled, veterinarian, Local("2031-03-10T23:59:00+05:00"), 1);
        var atEndOfLast =
            await CreateAsync(AppointmentStatus.Scheduled, veterinarian, Local("2031-03-12T23:59:00+05:00"), 1);
        await CreateAsync(AppointmentStatus.Scheduled, veterinarian, Local("2031-03-13T00:00:00+05:00"), 1);
        var own = $"veterinarianId={veterinarian}";

        var range = await ListAsync(admin, $"{own}&from=2031-03-10&to=2031-03-12");
        var oneDay = await ListAsync(admin, $"{own}&from=2031-03-10&to=2031-03-10");
        var fromOnly = await ListAsync(admin, $"{own}&from=2031-03-12");
        var toOnly = await ListAsync(admin, $"{own}&to=2031-03-09");

        Assert.Equal([atFirstMidnight, atEndOfFirst, atEndOfLast], Ids(range));
        Assert.Equal([atFirstMidnight, atEndOfFirst], Ids(oneDay));
        Assert.Equal(2, fromOnly.TotalCount);
        Assert.Equal(1, toOnly.TotalCount);
    }

    [Fact]
    public async Task Date_range_follows_the_configured_time_zone()
    {
        await using var factory = api.Factory.WithWebHostBuilder(
            builder => builder.UseSetting("Clinic:TimeZone", "America/New_York"));
        using var admin = await api.SignedInAsync(factory.CreateClient(), ApiFixture.SeededEmail(Role.Administrator));
        var veterinarian = await api.CreateVeterinarianAsync();
        // 23:00 on 9 March in New York, and 09:00 on 10 March in Tashkent.
        var appointment = await CreateAsync(
            AppointmentStatus.Scheduled, veterinarian, Local("2031-03-09T23:00:00-04:00"));

        var ninth = await ListAsync(admin, $"veterinarianId={veterinarian}&from=2031-03-09&to=2031-03-09");
        var me = await admin.GetFromJsonAsync<CurrentUserResponse>("/api/auth/me", Cancellation);

        Assert.Equal([appointment], Ids(ninth));
        Assert.Equal("America/New_York", me!.TimeZone);
    }

    [Fact]
    public async Task Current_user_is_told_the_default_clinic_time_zone()
    {
        using var vet = await api.CreateClientAsync(Role.Veterinarian);

        var me = await vet.GetFromJsonAsync<CurrentUserResponse>("/api/auth/me", Cancellation);

        Assert.Equal("Asia/Tashkent", me!.TimeZone);
    }

    [Fact]
    public async Task Pages_split_the_list_and_keep_the_total_count()
    {
        using var admin = await api.CreateClientAsync(Role.Administrator);
        var veterinarian = await api.CreateVeterinarianAsync();
        var ids = new List<Guid>();
        for (var hour = 0; hour < 5; hour++)
        {
            ids.Add(await CreateAsync(AppointmentStatus.Scheduled, veterinarian, Slot.AddHours(hour)));
        }

        var own = $"veterinarianId={veterinarian}&pageSize=2";

        var first = await ListAsync(admin, own);
        var second = await ListAsync(admin, $"{own}&page=2");
        var last = await ListAsync(admin, $"{own}&page=3");
        var after = await ListAsync(admin, $"{own}&page=4");
        var farAfter = await ListAsync(admin, $"{own}&page={int.MaxValue}");
        var exact = await ListAsync(admin, $"veterinarianId={veterinarian}&pageSize=5");

        Assert.Equal(ids[..2], Ids(first));
        Assert.Equal(ids[2..4], Ids(second));
        Assert.Equal(ids[4..], Ids(last));
        Assert.Empty(after.Items);
        Assert.Empty(farAfter.Items);
        Assert.Equal(ids, Ids(exact));
        Assert.All([first, second, last, after, farAfter, exact], page => Assert.Equal(5, page.TotalCount));
        Assert.Equal((2, 2), (second.Page, second.PageSize));
    }

    [Theory]
    [InlineData("pageSize=1")]
    [InlineData("pageSize=100")]
    public async Task Page_size_limits_are_accepted(string query)
    {
        using var admin = await api.CreateClientAsync(Role.Administrator);

        var response = await admin.GetAsync($"/api/appointments?{query}", Cancellation);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Theory]
    [InlineData("page=0", "page")]
    [InlineData("pageSize=0", "pageSize")]
    [InlineData("pageSize=101", "pageSize")]
    [InlineData("status=Done", "status")]
    [InlineData("status=1", "status")]
    [InlineData("from=10.03.2031", "from")]
    [InlineData("to=2031-02-30", "to")]
    [InlineData("from=2031-03-11&to=2031-03-10", "to")]
    public async Task Invalid_filter_returns_400_naming_it(string query, string field)
    {
        using var admin = await api.CreateClientAsync(Role.Administrator);

        var response = await admin.GetAsync($"/api/appointments?{query}", Cancellation);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>(Cancellation);
        Assert.Equal(field, Assert.Single(problem.GetProperty("errors").EnumerateObject()).Name);
    }

    [Theory]
    [InlineData("page=abc")]
    [InlineData("petId=abc")]
    public async Task Unreadable_parameter_returns_400(string query)
    {
        using var admin = await api.CreateClientAsync(Role.Administrator);

        var response = await admin.GetAsync($"/api/appointments?{query}", Cancellation);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    // BR-18
    [Theory]
    [InlineData(Role.Administrator, HttpStatusCode.OK)]
    [InlineData(Role.Veterinarian, HttpStatusCode.OK)]
    [InlineData(Role.PetOwner, HttpStatusCode.OK)]
    [InlineData(null, HttpStatusCode.Unauthorized)]
    public async Task List_is_read_by_signed_in_users_only(Role? role, HttpStatusCode expected)
    {
        using var client = role is { } signedIn ? await api.CreateClientAsync(signedIn) : api.CreateClient();

        var response = await client.GetAsync("/api/appointments", Cancellation);

        Assert.Equal(expected, response.StatusCode);
    }

    private static DateTimeOffset Local(string text) =>
        DateTimeOffset.Parse(text, System.Globalization.CultureInfo.InvariantCulture).ToUniversalTime();

    private static IEnumerable<Guid> Ids(AppointmentListResponse list) => list.Items.Select(item => item.Id);

    private static async Task<AppointmentListResponse> ListAsync(HttpClient client, string query) =>
        (await client.GetFromJsonAsync<AppointmentListResponse>($"/api/appointments?{query}", Cancellation))!;

    private Task<Guid> CreateAsync(
        AppointmentStatus status, Guid veterinarianId, DateTimeOffset startTime, int durationMinutes = 30) =>
        api.CreateAppointmentAsync(status, veterinarianId, startTime, durationMinutes);
}
