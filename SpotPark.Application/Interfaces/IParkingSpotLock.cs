namespace SpotPark.Application.Interfaces;

/// <summary>
/// Serialises writes that concern one parking spot (bookings, availability windows): the work runs in a database
/// transaction that first locks the spot's row, so a concurrent request for the same spot waits until this one
/// commits and then sees its result. Requests for different spots are not blocked.
/// </summary>
public interface IParkingSpotLock
{
    Task<T> RunExclusiveAsync<T>(int parkingSpotId, Func<Task<T>> work);
}
