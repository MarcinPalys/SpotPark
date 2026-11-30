namespace SpotPark.Application.Common;

public static class DateTimeExtensions
{
    /// <summary>
    /// Normalises an incoming date to UTC (PostgreSQL timestamptz requires DateTimeKind.Utc).
    /// Values without an offset are treated as UTC — clients should send ISO 8601 with "Z" or an offset.
    /// </summary>
    public static DateTime ToUtc(this DateTime value) => value.Kind switch
    {
        DateTimeKind.Utc => value,
        DateTimeKind.Local => value.ToUniversalTime(),
        _ => DateTime.SpecifyKind(value, DateTimeKind.Utc)
    };
}
