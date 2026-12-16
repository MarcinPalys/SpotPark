using Microsoft.Extensions.Options;
using SpotPark.Application.Common;
using SpotPark.Application.DTOs.Availability;
using SpotPark.Application.DTOs.Reservations;
using SpotPark.Application.Services;
using SpotPark.Domain.Exceptions;
using SpotPark.UnitTests.TestDoubles;
using static SpotPark.UnitTests.TestTime;

namespace SpotPark.UnitTests.Application;

/// <summary>
/// The race the application check cannot see: another request saved an overlapping row in the meantime and
/// the database EXCLUDE constraint rejects this save. Services must turn that into a normal "taken" answer.
/// </summary>
public class DatabaseConflictTests
{
    private readonly InMemoryStore _store = new();
    private readonly MutableTimeProvider _clock = new(Now);

    [Fact]
    public async Task Reservation_RejectedByDatabase_IsReportedAsAlreadyReserved()
    {
        var spot = _store.AddSpot("owner");
        _store.AddWindow(spot.Id, T(2, 8), T(2, 12));
        var service = new ReservationService(_store.Reservations, _store.Spots, _store.Availability, _clock,
            Options.Create(new PaymentOptions()), new PassThroughSpotLock());
        _store.Reservations.FailNextSave = new OverlapConflictException("EX_Reservations_NoOverlap");

        var (reservation, error) = await service.CreateAsync("driver",
            new CreateReservationRequest { ParkingSpotId = spot.Id, StartDate = T(2, 9), EndDate = T(2, 10) });

        Assert.Null(reservation);
        Assert.Equal("Parking spot is already reserved for the selected dates", error);
        Assert.Empty(_store.Reservations.Items);
    }

    [Fact]
    public async Task BookingAndWindowChanges_RunUnderTheSpotLock()
    {
        var spot = _store.AddSpot("owner");
        var spotLock = new PassThroughSpotLock();
        var availability = new AvailabilityService(_store.Availability, _store.Spots, _store.Reservations, _clock, spotLock);
        var reservations = new ReservationService(_store.Reservations, _store.Spots, _store.Availability, _clock,
            Options.Create(new PaymentOptions()), spotLock);

        var window = await availability.AddAsync(spot.Id, "owner", new CreateAvailabilityRequest { StartDate = T(2, 8), EndDate = T(2, 12) });
        await reservations.CreateAsync("driver", new CreateReservationRequest { ParkingSpotId = spot.Id, StartDate = T(2, 9), EndDate = T(2, 10) });
        await availability.DeleteAsync(spot.Id, window.Value!.Id, "owner");

        Assert.Equal([spot.Id, spot.Id, spot.Id], spotLock.LockedSpots);
    }

    [Fact]
    public async Task AvailabilityWindow_RejectedByDatabase_IsConflict()
    {
        var spot = _store.AddSpot("owner");
        var service = new AvailabilityService(_store.Availability, _store.Spots, _store.Reservations, _clock, new PassThroughSpotLock());
        _store.Availability.FailNextSave = new OverlapConflictException("EX_ParkingSpotAvailabilities_NoOverlap");

        var result = await service.AddAsync(spot.Id, "owner", new CreateAvailabilityRequest { StartDate = T(2, 8), EndDate = T(2, 12) });

        Assert.Equal(ServiceErrorType.Conflict, result.ErrorType);
    }
}
