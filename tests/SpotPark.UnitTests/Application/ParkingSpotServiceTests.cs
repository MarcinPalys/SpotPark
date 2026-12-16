using SpotPark.Application.Common;
using SpotPark.Application.DTOs.ParkingSpots;
using SpotPark.Application.Services;
using SpotPark.Application.Validation;
using SpotPark.UnitTests.TestDoubles;

namespace SpotPark.UnitTests.Application;

public class ParkingSpotValidatorTests
{
    [Fact]
    public void ValidData_HasNoErrors()
    {
        Assert.Empty(ParkingSpotValidator.Validate("Garaż", "Opis", "ul. Szewska 10, Kraków", 8.5m, 50.06, 19.94));
    }

    [Theory]
    [InlineData(0, "Cena za godzinę musi być większa od zera.")]
    [InlineData(-1, "Cena za godzinę musi być większa od zera.")]
    [InlineData(1000.01, "Cena za godzinę może wynosić najwyżej 1000 zł.")]
    [InlineData(8.999, "Cena może mieć najwyżej dwa miejsca po przecinku.")]
    public void InvalidPrice(decimal price, string expected)
    {
        Assert.Equal([expected], ParkingSpotValidator.Validate("Garaż", "", "Adres", price, 50, 19));
    }

    [Theory]
    [InlineData(90.0001, 19, "Szerokość geograficzna musi być w zakresie od -90 do 90.")]
    [InlineData(-91, 19, "Szerokość geograficzna musi być w zakresie od -90 do 90.")]
    [InlineData(50, 180.5, "Długość geograficzna musi być w zakresie od -180 do 180.")]
    [InlineData(double.NaN, 19, "Szerokość geograficzna musi być w zakresie od -90 do 90.")]
    [InlineData(0, 0, "Wskaż lokalizację miejsca na mapie.")]
    public void InvalidCoordinates(double lat, double lng, string expected)
    {
        Assert.Equal([expected], ParkingSpotValidator.Validate("Garaż", "", "Adres", 5m, lat, lng));
    }

    [Fact]
    public void BoundaryValues_AreAccepted()
    {
        Assert.Empty(ParkingSpotValidator.Validate(new string('t', 100), new string('d', 2000), new string('a', 200), 1000m, 90, -180));
    }

    [Fact]
    public void TooLongTexts_AndBlankRequiredFields_AreAllReported()
    {
        var errors = ParkingSpotValidator.Validate("   ", new string('d', 2001), new string('a', 201), 5m, 50, 19);

        Assert.Equal(
            ["Tytuł jest wymagany.", "Adres może mieć najwyżej 200 znaków.", "Opis może mieć najwyżej 2000 znaków."],
            errors);
    }

    [Fact]
    public void CoordinatesAreOptional_ForUpdates()
    {
        Assert.Empty(ParkingSpotValidator.Validate("Garaż", "", "Adres", 5m));
    }
}

public class ParkingSpotServiceTests
{
    private readonly InMemoryStore _store = new();
    private readonly ParkingSpotService _service;

    public ParkingSpotServiceTests() => _service = new ParkingSpotService(_store.Spots);

    private static CreateParkingSpotRequest Valid() => new()
    {
        Title = "  Garaż przy Rynku ", Description = " Brama na pilota ", Address = " ul. Szewska 10 ",
        Latitude = 50.06, Longitude = 19.94, PricePerHour = 8m
    };

    [Fact]
    public async Task Create_Valid_SavesTrimmedData()
    {
        var result = await _service.CreateAsync("owner", Valid());

        Assert.True(result.Success);
        var spot = Assert.Single(_store.Spots.Items);
        Assert.Equal("Garaż przy Rynku", spot.Title);
        Assert.Equal("ul. Szewska 10", spot.Address);
        Assert.Equal("Brama na pilota", spot.Description);
        Assert.Equal("owner", spot.OwnerId);
    }

    [Fact]
    public async Task Create_Invalid_SavesNothingAndListsErrors()
    {
        var request = Valid();
        request.PricePerHour = 0;
        request.Title = "";

        var result = await _service.CreateAsync("owner", request);

        Assert.Equal(ServiceErrorType.Validation, result.ErrorType);
        Assert.Equal(2, result.Errors.Count);
        Assert.Empty(_store.Spots.Items);
    }

    [Fact]
    public async Task Update_OtherOwner_IsNotFound_InvalidData_IsValidation()
    {
        var spot = _store.AddSpot("owner", pricePerHour: 5m);
        var update = new UpdateParkingSpotRequest { Title = "Nowy", Address = "Adres", PricePerHour = 6m, IsAvailable = true };

        Assert.Equal(ServiceErrorType.NotFound, (await _service.UpdateAsync(spot.Id, "intruder", update)).ErrorType);

        update.PricePerHour = -1;
        Assert.Equal(ServiceErrorType.Validation, (await _service.UpdateAsync(spot.Id, "owner", update)).ErrorType);
        Assert.Equal(5m, spot.PricePerHour);

        update.PricePerHour = 6m;
        Assert.True((await _service.UpdateAsync(spot.Id, "owner", update)).Success);
        Assert.Equal(6m, spot.PricePerHour);
    }
}
