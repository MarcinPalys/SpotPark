using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using SpotPark.Application.Interfaces;
using SpotPark.Domain.Entities;
using SpotPark.IntegrationTests.Infrastructure;

namespace SpotPark.IntegrationTests;

/// <summary>Owner offers a spot → driver finds it, books it and pays (mock gateway) — end to end over HTTP.</summary>
public class BookingFlowApiTests(SpotParkApiFactory factory) : ApiTestBase(factory)
{
    private const int Pending = 0, Confirmed = 1, Cancelled = 2;
    private const int PaymentCompleted = 1;

    [Fact]
    public async Task OwnerOffers_DriverSearchesBooksAndPays_ReservationConfirmed()
    {
        var owner = await CreateUser("Owner");
        var driver = await CreateUser("Driver");
        var day = Day();
        var spotId = await CreateSpot(owner, pricePerHour: 8m, lat: 50.0625, lng: 19.9345);
        Assert.Equal(HttpStatusCode.Created, (await AddWindow(owner, spotId, day.AddHours(6), day.AddHours(18))).StatusCode);

        // Search: the spot is free for 8–10 within 2 km of the Main Square
        var search = await Json(await Anonymous().GetAsync(
            $"/api/parking-spots/available?start={day.AddHours(8):O}&end={day.AddHours(10):O}&lat=50.0614&lng=19.9366&radius=2"));
        Assert.Contains(search.EnumerateArray(), s => s.GetProperty("id").GetInt32() == spotId);

        // Booking → Pending with a payment deadline
        var reserve = await Reserve(driver, spotId, day.AddHours(8), day.AddHours(10));
        Assert.Equal(HttpStatusCode.Created, reserve.StatusCode);
        var reservation = await Json(reserve);
        var reservationId = reservation.GetProperty("id").GetInt32();
        Assert.Equal(Pending, reservation.GetProperty("status").GetInt32());
        Assert.Equal(16m, reservation.GetProperty("totalCost").GetDecimal());

        // The slot is now taken: search no longer returns the spot, free slots exclude 8–10
        var searchAgain = await Json(await Anonymous().GetAsync(
            $"/api/parking-spots/available?start={day.AddHours(8):O}&end={day.AddHours(10):O}"));
        Assert.DoesNotContain(searchAgain.EnumerateArray(), s => s.GetProperty("id").GetInt32() == spotId);
        var free = await Json(await Anonymous().GetAsync(
            $"/api/parking-spots/{spotId}/availability/free-slots?from={day:O}&to={day.AddDays(1):O}"));
        Assert.Equal(2, free.GetArrayLength());

        // Payment: start → follow the gateway page → back on the frontend return URL
        var payment = await Json(await Authenticated(driver).PostAsJsonAsync("/api/payments", new { reservationId }));
        var paymentId = payment.GetProperty("id").GetInt32();
        var checkout = await Anonymous().GetAsync(new Uri(payment.GetProperty("redirectUrl").GetString()!).PathAndQuery);
        Assert.Equal(HttpStatusCode.Redirect, checkout.StatusCode);
        Assert.Equal($"http://localhost:5173/payments/return?paymentId={paymentId}", checkout.Headers.Location!.ToString());

        var paid = await Json(await Authenticated(driver).GetAsync($"/api/payments/{paymentId}"));
        Assert.Equal(PaymentCompleted, paid.GetProperty("status").GetInt32());
        var confirmed = await Json(await Authenticated(driver).GetAsync($"/api/reservations/{reservationId}"));
        Assert.Equal(Confirmed, confirmed.GetProperty("status").GetInt32());
    }

    [Fact]
    public async Task Booking_IsRejectedOutsideWindows_ForOverlaps_AndForOwnSpot()
    {
        var owner = await CreateUser("Owner");
        var driver = await CreateUser("Driver");
        var day = Day(4);
        var spotId = await CreateSpot(owner);
        await AddWindow(owner, spotId, day.AddHours(8), day.AddHours(12));

        var outside = await Reserve(driver, spotId, day.AddHours(11), day.AddHours(13));
        Assert.Equal(HttpStatusCode.BadRequest, outside.StatusCode);
        Assert.Equal("Parking spot is not offered by the owner for the selected time", (await Json(outside)).GetProperty("error").GetString());

        Assert.Equal(HttpStatusCode.Created, (await Reserve(driver, spotId, day.AddHours(8), day.AddHours(10))).StatusCode);
        var overlap = await Reserve(await CreateUser("Driver"), spotId, day.AddHours(9), day.AddHours(11));
        Assert.Equal("Parking spot is already reserved for the selected dates", (await Json(overlap)).GetProperty("error").GetString());

        var own = await Reserve(owner, spotId, day.AddHours(10), day.AddHours(11));
        Assert.Equal("You cannot reserve your own parking spot", (await Json(own)).GetProperty("error").GetString());
    }

    [Fact]
    public async Task OverlappingWindow_Returns409_AndWindowWithReservationCannotBeDeleted()
    {
        var owner = await CreateUser("Owner");
        var day = Day(5);
        var spotId = await CreateSpot(owner);
        var window = await Json(await AddWindow(owner, spotId, day.AddHours(8), day.AddHours(12)));

        Assert.Equal(HttpStatusCode.Conflict, (await AddWindow(owner, spotId, day.AddHours(10), day.AddHours(14))).StatusCode);

        await Reserve(await CreateUser("Driver"), spotId, day.AddHours(9), day.AddHours(10));
        var delete = await Authenticated(owner).DeleteAsync($"/api/parking-spots/{spotId}/availability/{window.GetProperty("id").GetInt32()}");
        Assert.Equal(HttpStatusCode.Conflict, delete.StatusCode);
    }

    [Fact]
    public async Task UnpaidReservation_ExpiresAfterDeadline_AndFreesTheSlot()
    {
        var owner = await CreateUser("Owner");
        var driver = await CreateUser("Driver");
        var day = Day(6);
        var spotId = await CreateSpot(owner);
        await AddWindow(owner, spotId, day.AddHours(8), day.AddHours(12));
        var reservationId = (await Json(await Reserve(driver, spotId, day.AddHours(8), day.AddHours(10)))).GetProperty("id").GetInt32();

        try
        {
            Factory.Clock.Advance(TimeSpan.FromMinutes(21)); // 15 min deadline + 5 min grace
            var expired = await Factory.GetService<IPaymentService>().ExpireUnpaidReservationsAsync();
            Assert.True(expired >= 1);

            var reservation = await Json(await Authenticated(driver).GetAsync($"/api/reservations/{reservationId}"));
            Assert.Equal(Cancelled, reservation.GetProperty("status").GetInt32());
            Assert.Equal(HttpStatusCode.Created, (await Reserve(await CreateUser("Driver"), spotId, day.AddHours(8), day.AddHours(10))).StatusCode);
        }
        finally
        {
            Factory.Clock.Reset();
        }
    }

    [Fact]
    public async Task PaymentWebhook_WithInvalidSignature_Returns400()
    {
        var response = await Anonymous().PostAsync("/api/payments/webhook/przelewy24",
            new StringContent("{\"SessionId\":\"SP-1-x\",\"Amount\":1,\"Currency\":\"PLN\",\"OrderId\":1,\"Sign\":\"forged\"}"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Database_RejectsAvailabilityWindowThatEndsBeforeItStarts()
    {
        // CHECK constraint from the migration — protects data even if the API validation is bypassed.
        var owner = await CreateUser("Owner");
        var spotId = await CreateSpot(owner);
        await using var db = Factory.CreateDbContext();
        db.ParkingSpotAvailabilities.Add(new ParkingSpotAvailability
        {
            ParkingSpotId = spotId, StartDate = Day().AddHours(10), EndDate = Day().AddHours(9)
        });

        var ex = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        Assert.Contains("CK_ParkingSpotAvailability_Range", ex.InnerException!.Message);
    }
}
