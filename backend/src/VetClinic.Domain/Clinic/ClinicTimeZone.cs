namespace VetClinic.Domain.Clinic;

/// <summary>The one time zone of the clinic, which defines its calendar dates (A16).</summary>
public sealed class ClinicTimeZone
{
    public const string DefaultId = "Asia/Tashkent";

    private readonly TimeZoneInfo _zone;

    /// <param name="id">An IANA time zone ID, which browsers understand too.</param>
    /// <exception cref="ArgumentException">There is no IANA time zone with this ID.</exception>
    public ClinicTimeZone(string id)
    {
        if (!TimeZoneInfo.TryFindSystemTimeZoneById(id, out var zone) || !zone.HasIanaId)
        {
            throw new ArgumentException($"'{id}' is not an IANA time zone ID.", nameof(id));
        }

        _zone = zone;
    }

    public string Id => _zone.Id;

    /// <summary>The calendar date in the clinic at this moment.</summary>
    public DateOnly DateOf(DateTimeOffset moment) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(moment, _zone).DateTime);

    /// <summary>
    /// The first moment of this date in the clinic, in UTC. A moment outside the range of
    /// <see cref="DateTimeOffset"/> becomes its nearest limit.
    /// </summary>
    public DateTimeOffset StartOfDay(DateOnly date)
    {
        var local = date.ToDateTime(TimeOnly.MinValue);
        // A change of the clocks at midnight can leave the first minutes of a day out.
        while (_zone.IsInvalidTime(local))
        {
            local = local.AddMinutes(15);
        }

        // When midnight happens twice, the day starts at the first one, which has the larger offset.
        var offset = _zone.IsAmbiguousTime(local)
            ? _zone.GetAmbiguousTimeOffsets(local).Max()
            : _zone.GetUtcOffset(local);
        var ticks = Math.Clamp(local.Ticks - offset.Ticks, DateTime.MinValue.Ticks, DateTime.MaxValue.Ticks);

        return new DateTimeOffset(ticks, TimeSpan.Zero);
    }
}
