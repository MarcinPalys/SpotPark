namespace SpotPark.Domain.Exceptions;

/// <summary>
/// The database refused to save a booking or availability window because it overlaps an existing one
/// for the same parking spot (PostgreSQL EXCLUDE constraint). Happens when two requests race each other.
/// </summary>
public class OverlapConflictException(string constraintName, Exception? inner = null)
    : Exception($"Overlap rejected by database constraint {constraintName}", inner)
{
    public string ConstraintName { get; } = constraintName;
}
