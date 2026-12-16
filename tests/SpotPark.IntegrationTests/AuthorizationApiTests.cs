using System.Net;
using System.Net.Http.Json;
using SpotPark.IntegrationTests.Infrastructure;

namespace SpotPark.IntegrationTests;

public class AuthorizationApiTests(SpotParkApiFactory factory) : ApiTestBase(factory)
{
    private static readonly object Spot = new
    {
        title = "Miejsce", description = "", address = "ul. Długa 5, Kraków", latitude = 50.07, longitude = 19.94, pricePerHour = 5
    };

    [Fact]
    public async Task AddingSpot_Anonymous401_Driver403_Owner201()
    {
        var driver = await CreateUser("Driver");
        var owner = await CreateUser("Owner");

        Assert.Equal(HttpStatusCode.Unauthorized, (await Anonymous().PostAsJsonAsync("/api/parking-spots", Spot)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Authenticated(driver).PostAsJsonAsync("/api/parking-spots", Spot)).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await Authenticated(owner).PostAsJsonAsync("/api/parking-spots", Spot)).StatusCode);
    }

    [Fact]
    public async Task Forbidden_IsA403_NotARedirectToALoginPage()
    {
        var driver = await CreateUser("Driver");

        var response = await Authenticated(driver).GetAsync("/api/parking-spots/my");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Null(response.Headers.Location);
    }

    [Fact]
    public async Task Owner_CannotEditOrDeleteAnotherOwnersSpot()
    {
        var owner = await CreateUser("Owner");
        var otherOwner = await CreateUser("Owner");
        var spotId = await CreateSpot(owner);

        var update = await Authenticated(otherOwner).PutAsJsonAsync($"/api/parking-spots/{spotId}",
            new { title = "Przejęte", description = "", address = "x", pricePerHour = 1, isAvailable = true });
        var delete = await Authenticated(otherOwner).DeleteAsync($"/api/parking-spots/{spotId}");
        var window = await AddWindow(otherOwner, spotId, Day().AddHours(8), Day().AddHours(10));

        Assert.Equal(HttpStatusCode.NotFound, update.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, delete.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, window.StatusCode);
    }

    [Fact]
    public async Task BecomeOwner_GivesNewTokenThatCanAddSpots()
    {
        var driver = await CreateUser("Driver");

        var response = await Authenticated(driver).PostAsync("/api/auth/become-owner", null);
        var newToken = (await Json(response)).GetProperty("token").GetString()!;

        Assert.Equal(HttpStatusCode.Forbidden, (await Authenticated(driver).PostAsJsonAsync("/api/parking-spots", Spot)).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await Authenticated(newToken).PostAsJsonAsync("/api/parking-spots", Spot)).StatusCode);
    }

    [Fact]
    public async Task Reservations_RequireLogin()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await Anonymous().GetAsync("/api/reservations")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Anonymous().PostAsJsonAsync("/api/payments", new { reservationId = 1 })).StatusCode);
    }
}
