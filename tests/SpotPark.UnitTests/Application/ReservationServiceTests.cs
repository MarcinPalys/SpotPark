using Microsoft.Extensions.Options;
using SpotPark.Application.Common;
using SpotPark.Application.DTOs.Reservations;
using SpotPark.Application.Services;
using SpotPark.Domain.Entities;
using SpotPark.Domain.Enums;
using SpotPark.UnitTests.TestDoubles;
using static SpotPark.UnitTests.TestTime;

namespace SpotPark.UnitTests.Application;

public class ReservationServiceTests
{
    private readonly InMemoryStore _store = new();
    private readonly MutableTimeProvider _clock = new(Now);
    private readonly ReservationService _service;
    private readonly ParkingSpot _spot;

    public ReservationServiceTests()
    {
        _service = new ReservationService(_store.Reservations, _store.Spots, _store.Availability, _clock,
            Options.Create(new PaymentOptions { PaymentDeadlineMinutes = 15 }), new PassThroughSpotLock());
        _spot = _store.AddSpot("owner", pricePerHour: 8m);
        _store.AddWindow(_spot.Id, T(2, 8), T(2, 12));
        _store.AddWindow(_spot.Id, T(2, 12), T(2, 20));
    }

    private Task<(ReservationResponse? Reservation, string? Error)> Reserve(string driver, DateTime start, DateTime end, int? spotId = null) =>
        _service.CreateAsync(driver, new CreateReservationRequest { ParkingSpotId = spotId ?? _spot.Id, StartDate = start, EndDate = end });

    [Fact]
    public async Task Create_InsideWindows_IsPendingWithDeadlineAndCost()
    {
        var (reservation, error) = await Reserve("driver", T(2, 10), T(2, 14));

        Assert.Null(error);
        Assert.Equal(ReservationStatus.Pending, reservation!.Status);
        Assert.Equal(Now.AddMinutes(15), reservation.PaymentDeadline);
        Assert.Equal(32m, reservation.TotalCost); // 4 h × 8 PLN, across two back-to-back windows
    }

    [Fact]
    public async Task Create_PartlyOutsideWindows_IsRejected()
    {
        var (_, error) = await Reserve("driver", T(2, 19), T(2, 21));

        Assert.Equal("Parking spot is not offered by the owner for the selected time", error);
    }

    [Fact]
    public async Task Create_OnDayWithoutWindows_IsRejected()
    {
        var (_, error) = await Reserve("driver", T(5, 10), T(5, 11));

        Assert.Equal("Parking spot is not offered by the owner for the selected time", error);
    }

    [Fact]
    public async Task Create_OverlappingPendingReservation_IsRejected()
    {
        await Reserve("driver", T(2, 10), T(2, 12));

        var (_, error) = await Reserve("driver2", T(2, 11), T(2, 13));

        Assert.Equal("Parking spot is already reserved for the selected dates", error);
    }

    [Fact]
    public async Task Create_AfterCancelledReservation_IsAllowed()
    {
        var (first, _) = await Reserve("driver", T(2, 10), T(2, 12));
        await _service.CancelAsync(first!.Id, "driver");

        var (second, error) = await Reserve("driver2", T(2, 10), T(2, 12));

        Assert.Null(error);
        Assert.NotNull(second);
    }

    [Fact]
    public async Task Create_BackToBackReservations_AreAllowed()
    {
        await Reserve("driver", T(2, 10), T(2, 12));

        var (_, error) = await Reserve("driver2", T(2, 12), T(2, 13));

        Assert.Null(error);
    }

    [Fact]
    public async Task Create_OwnSpot_IsRejected()
    {
        var (_, error) = await Reserve("owner", T(2, 10), T(2, 11));

        Assert.Equal("You cannot reserve your own parking spot", error);
    }

    [Fact]
    public async Task Create_InThePast_IsRejected()
    {
        _clock.UtcNow = T(2, 11);

        var (_, error) = await Reserve("driver", T(2, 10), T(2, 12));

        Assert.Equal("Start date cannot be in the past", error);
    }

    [Fact]
    public async Task Create_EndBeforeStart_IsRejected()
    {
        var (_, error) = await Reserve("driver", T(2, 12), T(2, 10));

        Assert.Equal("Start date must be before end date", error);
    }

    [Fact]
    public async Task Create_UnavailableSpot_IsRejected()
    {
        _spot.IsAvailable = false;

        var (_, error) = await Reserve("driver", T(2, 10), T(2, 11));

        Assert.Equal("Parking spot is not available", error);
    }

    [Fact]
    public async Task Create_UnknownSpot_IsRejected()
    {
        var (_, error) = await Reserve("driver", T(2, 10), T(2, 11), spotId: 999);

        Assert.Equal("Parking spot not found", error);
    }

    [Fact]
    public async Task Cancel_ByOtherUser_Fails()
    {
        var (reservation, _) = await Reserve("driver", T(2, 10), T(2, 11));

        Assert.False(await _service.CancelAsync(reservation!.Id, "someone-else"));
        Assert.Equal(ReservationStatus.Pending, _store.Reservations.Items.Single().Status);
    }

    [Fact]
    public async Task Cancel_PendingReservation_MarksPendingPaymentFailed()
    {
        var (reservation, _) = await Reserve("driver", T(2, 10), T(2, 11));
        await _store.Payments.AddAsync(new Payment { ReservationId = reservation!.Id, Status = PaymentStatus.Pending });

        Assert.True(await _service.CancelAsync(reservation.Id, "driver"));
        Assert.Equal(PaymentStatus.Failed, _store.Payments.Items.Single().Status);
    }

    [Fact]
    public async Task Cancel_Twice_SecondFails()
    {
        var (reservation, _) = await Reserve("driver", T(2, 10), T(2, 11));

        Assert.True(await _service.CancelAsync(reservation!.Id, "driver"));
        Assert.False(await _service.CancelAsync(reservation.Id, "driver"));
    }
}
