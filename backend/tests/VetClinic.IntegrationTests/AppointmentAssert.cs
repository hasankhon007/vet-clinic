using System.Text.Json;
using System.Text.Json.Nodes;
using VetClinic.WebApi.Endpoints;

namespace VetClinic.IntegrationTests;

internal static class AppointmentAssert
{
    /// <summary>Compares every field. Record equality would compare the list of transitions by reference.</summary>
    public static void Same(AppointmentResponse expected, AppointmentResponse actual) =>
        Assert.Equal(JsonSerializer.Serialize(expected), JsonSerializer.Serialize(actual));

    /// <summary>Compares every field that the list has. It has all of them but the medical texts, line items, prescriptions and payments.</summary>
    public static void SameInList(AppointmentResponse expected, AppointmentListItemResponse actual)
    {
        var fields = JsonSerializer.SerializeToNode(expected)!.AsObject();
        Assert.True(fields.Remove(nameof(AppointmentResponse.Anamnesis)));
        Assert.True(fields.Remove(nameof(AppointmentResponse.ExaminationNotes)));
        Assert.True(fields.Remove(nameof(AppointmentResponse.Diagnosis)));
        Assert.True(fields.Remove(nameof(AppointmentResponse.LineItems)));
        Assert.True(fields.Remove(nameof(AppointmentResponse.Total)));
        Assert.True(fields.Remove(nameof(AppointmentResponse.Prescriptions)));
        Assert.True(fields.Remove(nameof(AppointmentResponse.Payments)));
        Assert.True(fields.Remove(nameof(AppointmentResponse.Balance)));
        Assert.True(fields.Remove(nameof(AppointmentResponse.CanRecordPayment)));
        Assert.Equal(fields.ToJsonString(), JsonSerializer.SerializeToNode(actual)!.ToJsonString());
    }
}
