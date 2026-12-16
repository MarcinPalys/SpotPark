using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc.Testing;

namespace SpotPark.IntegrationTests.Infrastructure;

/// <summary>Helpers that drive the API the way a client would (HTTP + JSON only).</summary>
[Collection(ApiCollection.Name)]
public abstract class ApiTestBase(SpotParkApiFactory factory)
{
    protected const string Password = "Haslo123";

    protected SpotParkApiFactory Factory { get; } = factory;

    protected HttpClient Anonymous() =>
        Factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

    protected HttpClient Authenticated(string token)
    {
        var client = Anonymous();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    protected static string UniqueEmail(string prefix) => $"{prefix}.{Guid.NewGuid():N}"[..20] + "@spotpark.test";

    /// <summary>A day far enough ahead that "now" never interferes.</summary>
    protected static DateTime Day(int daysAhead = 3) => DateTime.UtcNow.Date.AddDays(daysAhead);

    protected static async Task<JsonElement> Json(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;

    protected Task<HttpResponseMessage> Register(string email, string accountType = "Driver", string password = Password) =>
        Anonymous().PostAsJsonAsync("/api/auth/register",
            new { email, password, firstName = "Anna", lastName = "Testowa", accountType });

    protected Task<HttpResponseMessage> Login(string email, string password = Password) =>
        Anonymous().PostAsJsonAsync("/api/auth/login", new { email, password });

    /// <summary>Follows the link from the captured confirmation e-mail; returns where the API redirected to.</summary>
    protected async Task<string> ClickConfirmationLink(string email)
    {
        var body = Factory.Emails.LastBodyFor(email);
        var href = WebUtility.HtmlDecode(Regex.Match(body, "href=\"([^\"]+)\"").Groups[1].Value);
        var response = await Anonymous().GetAsync(new Uri(href).PathAndQuery);
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        return response.Headers.Location!.ToString();
    }

    /// <summary>Registers, confirms the e-mail and logs in. Returns the JWT.</summary>
    protected async Task<string> CreateUser(string accountType = "Driver", string? email = null)
    {
        email ??= UniqueEmail(accountType.ToLowerInvariant());
        (await Register(email, accountType)).EnsureSuccessStatusCode();
        await ClickConfirmationLink(email);
        var login = await Login(email);
        login.EnsureSuccessStatusCode();
        return (await Json(login)).GetProperty("token").GetString()!;
    }

    protected async Task<int> CreateSpot(string ownerToken, decimal pricePerHour = 10m, double lat = 50.0625, double lng = 19.9345)
    {
        var response = await Authenticated(ownerToken).PostAsJsonAsync("/api/parking-spots", new
        {
            title = "Garaż testowy", description = "Test", address = "ul. Szewska 10, Kraków",
            latitude = lat, longitude = lng, pricePerHour
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await Json(response)).GetProperty("id").GetInt32();
    }

    protected Task<HttpResponseMessage> AddWindow(string ownerToken, int spotId, DateTime start, DateTime end) =>
        Authenticated(ownerToken).PostAsJsonAsync($"/api/parking-spots/{spotId}/availability", new { startDate = start, endDate = end });

    protected Task<HttpResponseMessage> Reserve(string token, int spotId, DateTime start, DateTime end) =>
        Authenticated(token).PostAsJsonAsync("/api/reservations", new { parkingSpotId = spotId, startDate = start, endDate = end });
}
