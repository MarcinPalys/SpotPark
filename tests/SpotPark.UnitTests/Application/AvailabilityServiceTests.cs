using SpotPark.Application.Common;
using SpotPark.Application.DTOs.Availability;
using SpotPark.Application.Services;
using SpotPark.Domain.Entities;
using SpotPark.Domain.Enums;
using SpotPark.UnitTests.TestDoubles;
using static SpotPark.UnitTests.TestTime;

namespace SpotPark.UnitTests.Application;

public class AvailabilityServiceTests
{
    private readonly InMemoryStore _store = new();
    private readonly MutableTimeProvider _clock = new(Now);
    private readonly AvailabilityService _service;
    private readonly ParkingSpot _spot;

    public AvailabilityServiceTests()
    {
        _service = new AvailabilityService(_store.Availability, _store.Spots, _store.Reservations, _clock, new PassThroughSpotLock());
        _spot = _store.AddSpot("owner");
    }

    private static CreateAvailabilityRequest Window(DateTime start, DateTime end) => new() { StartDate = start, EndDate = end };

    [Fact]
    public async Task Add_ByOwner_StoresWindow()
    {
        var result = await _service.AddAsync(_spot.Id, "owner", Window(T(2, 8), T(2, 16)));

        Assert.True(result.Success);
        Assert.Single(_store.Availability.Items);
        Assert.Equal(T(2, 8), result.Value!.StartDate);
    }

    [Fact]
    public async Task Add_ByOtherUser_IsNotFound()
    {
        var result = await _service.AddAsync(_spot.Id, "intruder", Window(T(2, 8), T(2, 16)));

        Assert.Equal(ServiceErrorType.NotFound, result.ErrorType);
        Assert.Empty(_store.Availability.Items);
    }

    [Fact]
    public async Task Add_ForUnknownSpot_IsNotFound()
    {
        Assert.Equal(ServiceErrorType.NotFound, (await _service.AddAsync(999, "owner", Window(T(2, 8), T(2, 9)))).ErrorType);
    }

    [Fact]
    public async Task Add_OverlappingWindow_IsConflict()
    {
        _store.AddWindow(_spot.Id, T(2, 8), T(2, 16));

        var result = await _service.AddAsync(_spot.Id, "owner", Window(T(2, 10), T(2, 18)));

        Assert.Equal(ServiceErrorType.Conflict, result.ErrorType);
    }

    [Fact]
    public async Task Add_AdjacentWindow_IsAccepted()
    {
        _store.AddWindow(_spot.Id, T(2, 8), T(2, 16));

        Assert.True((await _service.AddAsync(_spot.Id, "owner", Window(T(2, 16), T(2, 20)))).Success);
    }

    [Theory]
    [InlineData(10, 9)]   // end before start
    [InlineData(10, 10)]  // empty
    public async Task Add_InvalidRange_IsValidationError(int startHour, int endHour)
    {
        var result = await _service.AddAsync(_spot.Id, "owner", Window(T(2, startHour), T(2, endHour)));

        Assert.Equal(ServiceErrorType.Validation, result.ErrorType);
    }

    [Fact]
    public async Task Add_WindowEndingInThePast_IsValidationError()
    {
        _clock.UtcNow = T(5, 0);

        Assert.Equal(ServiceErrorType.Validation, (await _service.AddAsync(_spot.Id, "owner", Window(T(2, 8), T(2, 9)))).ErrorType);
    }

    [Fact]
    public async Task Add_WindowLongerThanAYear_IsValidationError()
    {
        var result = await _service.AddAsync(_spot.Id, "owner", Window(T(2, 0), T(2, 0).AddDays(367)));

        Assert.Equal(ServiceErrorType.Validation, result.ErrorType);
    }

    [Fact]
    public async Task Add_NormalisesLocalTimeToUtc()
    {
        var local = new DateTime(2027, 1, 2, 9, 0, 0, DateTimeKind.Local);

        var result = await _service.AddAsync(_spot.Id, "owner", Window(local, local.AddHours(2)));

        Assert.Equal(DateTimeKind.Utc, result.Value!.StartDate.Kind);
        Assert.Equal(local.ToUniversalTime(), result.Value.StartDate);
    }

    [Fact]
    public async Task FreeSlots_AreWindowsMinusActiveReservations()
    {
        _store.AddWindow(_spot.Id, T(2, 8), T(2, 12));
        _store.AddWindow(_spot.Id, T(2, 12), T(2, 20));
        await _store.Reservations.AddAsync(new Reservation { ParkingSpotId = _spot.Id, StartDate = T(2, 14), EndDate = T(2, 18), Status = ReservationStatus.Confirmed });
        await _store.Reservations.AddAsync(new Reservation { ParkingSpotId = _spot.Id, StartDate = T(2, 9), EndDate = T(2, 10), Status = ReservationStatus.Cancelled });

        var result = await _service.GetFreeSlotsAsync(_spot.Id, T(2, 0), T(3, 0));

        Assert.Equal([(T(2, 8), T(2, 14)), (T(2, 18), T(2, 20))], result.Value!.Select(s => (s.StartDate, s.EndDate)));
    }

    [Fact]
    public async Task FreeSlots_NeverStartInThePast()
    {
        _store.AddWindow(_spot.Id, T(2, 8), T(2, 12));
        _clock.UtcNow = T(2, 10);

        var result = await _service.GetFreeSlotsAsync(_spot.Id, T(2, 0), T(3, 0));

        Assert.Equal([(T(2, 10), T(2, 12))], result.Value!.Select(s => (s.StartDate, s.EndDate)));
    }

    [Fact]
    public async Task FreeSlots_OfUnavailableSpot_AreEmpty()
    {
        _spot.IsAvailable = false;
        _store.AddWindow(_spot.Id, T(2, 8), T(2, 12));

        Assert.Empty((await _service.GetFreeSlotsAsync(_spot.Id, T(2, 0), T(3, 0))).Value!);
    }

    [Fact]
    public async Task FreeSlots_RangeLongerThan92Days_IsValidationError()
    {
        Assert.Equal(ServiceErrorType.Validation, (await _service.GetFreeSlotsAsync(_spot.Id, T(2, 0), T(2, 0).AddDays(100))).ErrorType);
    }

    [Fact]
    public async Task Delete_WindowWithUpcomingReservation_IsConflict()
    {
        var window = _store.AddWindow(_spot.Id, T(2, 8), T(2, 16));
        await _store.Reservations.AddAsync(new Reservation { ParkingSpotId = _spot.Id, StartDate = T(2, 9), EndDate = T(2, 10), Status = ReservationStatus.Confirmed });

        var result = await _service.DeleteAsync(_spot.Id, window.Id, "owner");

        Assert.Equal(ServiceErrorType.Conflict, result.ErrorType);
        Assert.Single(_store.Availability.Items);
    }

    [Fact]
    public async Task Delete_WindowWithOnlyCancelledReservations_Succeeds()
    {
        var window = _store.AddWindow(_spot.Id, T(2, 8), T(2, 16));
        await _store.Reservations.AddAsync(new Reservation { ParkingSpotId = _spot.Id, StartDate = T(2, 9), EndDate = T(2, 10), Status = ReservationStatus.Cancelled });

        Assert.True((await _service.DeleteAsync(_spot.Id, window.Id, "owner")).Success);
        Assert.Empty(_store.Availability.Items);
    }

    [Fact]
    public async Task Delete_WindowOfAnotherSpot_IsNotFound()
    {
        var otherSpot = _store.AddSpot("owner");
        var window = _store.AddWindow(otherSpot.Id, T(2, 8), T(2, 16));

        Assert.Equal(ServiceErrorType.NotFound, (await _service.DeleteAsync(_spot.Id, window.Id, "owner")).ErrorType);
    }
}
