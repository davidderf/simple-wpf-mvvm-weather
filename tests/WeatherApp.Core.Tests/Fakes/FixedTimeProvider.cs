namespace WeatherApp.Core.Tests.Fakes;

/// <summary>A clock stopped at one moment, in a chosen local time zone.</summary>
public sealed class FixedTimeProvider(DateTimeOffset utcNow, TimeZoneInfo localTimeZone) : TimeProvider
{
    public override DateTimeOffset GetUtcNow() => utcNow;

    public override TimeZoneInfo LocalTimeZone => localTimeZone;
}
