using System.Text.Json;
using VetClinic.WebApi.Endpoints;

namespace VetClinic.IntegrationTests;

internal static class AppointmentAssert
{
    /// <summary>Compares every field. Record equality would compare the list of transitions by reference.</summary>
    public static void Same(AppointmentResponse expected, AppointmentResponse actual) =>
        Assert.Equal(JsonSerializer.Serialize(expected), JsonSerializer.Serialize(actual));
}
