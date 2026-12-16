using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using SpotPark.Domain.Entities;
using SpotPark.Domain.Enums;
using SpotPark.IntegrationTests.Infrastructure;

namespace SpotPark.IntegrationTests;

/// <summary>
/// Rules enforced by PostgreSQL itself (EXCLUDE and CHECK constraints), so they hold even when
/// several requests race each other or the API validation is bypassed.
/// </summary>
public class ConcurrencyAndConstraintsApiTests(SpotParkApiFactory factory) : ApiTestBase(factory)
{
    [Fact]
    public async Task ParallelBookingsOfTheSameSlot_ExactlyOneSucceeds()
    {
        const int drivers = 10;
        var owner = await CreateUser("Owner");
        var day = Day(10);
        var spotId = await CreateSpot(owner);
        await AddWindow(owner, spotId, day.AddHours(8), day.AddHours(18));
        var tokens = new List<string>();
        for (var i = 0; i < drivers; i++) tokens.Add(await CreateUser("Driver"));

        // All requests start at the same moment and overlap each other (9–11).
        using var start = new ManualResetEventSlim(false);
        var tasks = tokens.Select(token => Task.Run(async () =>
        {
            start.Wait();
            return await Reserve(token, spotId, day.AddHours(9), day.AddHours(11));
        })).ToList();
        start.Set();
        var responses = await Task.WhenAll(tasks);

        Assert.Equal(1, responses.Count(r => r.StatusCode == HttpStatusCode.Created));
        foreach (var rejected in responses.Where(r => r.StatusCode != HttpStatusCode.Created))
        {
            Assert.Equal(HttpStatusCode.BadRequest, rejected.StatusCode);
            Assert.Equal("Parking spot is already reserved for the selected dates", (await Json(rejected)).GetProperty("error").GetString());
        }

        await using var db = Factory.CreateDbContext();
        Assert.Equal(1, await db.Reservations.CountAsync(r => r.ParkingSpotId == spotId && r.Status != ReservationStatus.Cancelled));
    }

    [Fact]
    public async Task ParallelOverlappingWindows_ExactlyOneSucceeds()
    {
        var owner = await CreateUser("Owner");
        var day = Day(11);
        var spotId = await CreateSpot(owner);

        using var start = new ManualResetEventSlim(false);
        var tasks = Enumerable.Range(0, 6).Select(i => Task.Run(async () =>
        {
            start.Wait();
            return await AddWindow(owner, spotId, day.AddHours(8 + i % 2), day.AddHours(12 + i % 2));
        })).ToList();
        start.Set();
        var responses = await Task.WhenAll(tasks);

        Assert.Equal(1, responses.Count(r => r.StatusCode == HttpStatusCode.Created));
        Assert.All(responses.Where(r => r.StatusCode != HttpStatusCode.Created),
            r => Assert.Equal(HttpStatusCode.Conflict, r.StatusCode));
    }

    [Fact]
    public async Task Database_RejectsOverlappingReservation_EvenWhenWrittenDirectly()
    {
        var (spotId, driverId) = await SpotWithDriver(12);
        var day = Day(12);
        await using var db = Factory.CreateDbContext();
        db.Reservations.Add(NewReservation(spotId, driverId, day.AddHours(9), day.AddHours(11)));
        await db.SaveChangesAsync();

        db.Reservations.Add(NewReservation(spotId, driverId, day.AddHours(10), day.AddHours(12)));

        var ex = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        var pg = Assert.IsType<PostgresException>(ex.InnerException);
        Assert.Equal(PostgresErrorCodes.ExclusionViolation, pg.SqlState);
        Assert.Equal("EX_Reservations_NoOverlap", pg.ConstraintName);
    }

    [Fact]
    public async Task Database_AllowsBackToBackAndCancelledOverlaps()
    {
        var (spotId, driverId) = await SpotWithDriver(13);
        var day = Day(13);
        await using var db = Factory.CreateDbContext();
        db.Reservations.Add(NewReservation(spotId, driverId, day.AddHours(9), day.AddHours(11)));
        db.Reservations.Add(NewReservation(spotId, driverId, day.AddHours(11), day.AddHours(12)));          // back-to-back: [) ranges
        db.Reservations.Add(NewReservation(spotId, driverId, day.AddHours(9), day.AddHours(12), ReservationStatus.Cancelled));

        await db.SaveChangesAsync();
    }

    [Fact]
    public async Task Database_RejectsOverlappingAvailabilityWindow_EvenWhenWrittenDirectly()
    {
        var (spotId, _) = await SpotWithDriver(14);
        var day = Day(14);
        await using var db = Factory.CreateDbContext();
        db.ParkingSpotAvailabilities.Add(new ParkingSpotAvailability { ParkingSpotId = spotId, StartDate = day.AddHours(8), EndDate = day.AddHours(12) });
        await db.SaveChangesAsync();

        db.ParkingSpotAvailabilities.Add(new ParkingSpotAvailability { ParkingSpotId = spotId, StartDate = day.AddHours(11), EndDate = day.AddHours(13) });

        var ex = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        Assert.Equal("EX_ParkingSpotAvailabilities_NoOverlap", Assert.IsType<PostgresException>(ex.InnerException).ConstraintName);
    }

    [Theory]
    [InlineData(0, 50.06, 19.94, "CK_ParkingSpot_Price")]
    [InlineData(1500, 50.06, 19.94, "CK_ParkingSpot_Price")]
    [InlineData(10, 95, 19.94, "CK_ParkingSpot_Coordinates")]
    [InlineData(10, 50.06, -200, "CK_ParkingSpot_Coordinates")]
    public async Task Database_RejectsInvalidSpotData(decimal price, double lat, double lng, string constraint)
    {
        var (_, ownerId) = await SpotWithDriver(15);
        await using var db = Factory.CreateDbContext();
        db.ParkingSpots.Add(new ParkingSpot { Title = "X", Address = "Y", PricePerHour = price, Latitude = lat, Longitude = lng, OwnerId = ownerId });

        var ex = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        Assert.Equal(constraint, Assert.IsType<PostgresException>(ex.InnerException).ConstraintName);
    }

    [Fact]
    public async Task CreateSpot_InvalidData_Returns400WithAllErrors()
    {
        var owner = await CreateUser("Owner");

        var response = await Authenticated(owner).PostAsJsonAsync("/api/parking-spots", new
        {
            title = "", description = new string('x', 2001), address = "  ", latitude = 91.0, longitude = 19.9, pricePerHour = -5
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var errors = (await Json(response)).GetProperty("errors").EnumerateArray().Select(e => e.GetString()).ToList();
        Assert.Contains("Tytuł jest wymagany.", errors);
        Assert.Contains("Adres jest wymagany.", errors);
        Assert.Contains("Opis może mieć najwyżej 2000 znaków.", errors);
        Assert.Contains("Cena za godzinę musi być większa od zera.", errors);
        Assert.Contains("Szerokość geograficzna musi być w zakresie od -90 do 90.", errors);
    }

    [Fact]
    public async Task UpdateSpot_InvalidPrice_Returns400_AndKeepsOldData()
    {
        var owner = await CreateUser("Owner");
        var spotId = await CreateSpot(owner, pricePerHour: 7m);

        var response = await Authenticated(owner).PutAsJsonAsync($"/api/parking-spots/{spotId}",
            new { title = "Nowy", description = "", address = "ul. Długa 1", pricePerHour = 0, isAvailable = true });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var spot = await Json(await Anonymous().GetAsync($"/api/parking-spots/{spotId}"));
        Assert.Equal(7m, spot.GetProperty("pricePerHour").GetDecimal());
    }

    private async Task<(int SpotId, string UserId)> SpotWithDriver(int daysAhead)
    {
        var owner = await CreateUser("Owner");
        var spotId = await CreateSpot(owner);
        await using var db = Factory.CreateDbContext();
        var ownerId = (await db.ParkingSpots.SingleAsync(s => s.Id == spotId)).OwnerId;
        return (spotId, ownerId);
    }

    private static Reservation NewReservation(int spotId, string driverId, DateTime start, DateTime end,
        ReservationStatus status = ReservationStatus.Confirmed) => new()
    {
        ParkingSpotId = spotId, DriverId = driverId, StartDate = start, EndDate = end, TotalCost = 10m, Status = status
    };
}
