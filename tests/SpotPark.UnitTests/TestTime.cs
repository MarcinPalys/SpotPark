namespace SpotPark.UnitTests;

/// <summary>Readable UTC timestamps in January 2027 for test scenarios.</summary>
public static class TestTime
{
    public static DateTime T(int day, int hour, int minute = 0) =>
        new(2027, 1, day, hour, minute, 0, DateTimeKind.Utc);

    /// <summary>"Now" in most tests: 1 January 2027, 00:00 UTC.</summary>
    public static readonly DateTime Now = T(1, 0);
}
