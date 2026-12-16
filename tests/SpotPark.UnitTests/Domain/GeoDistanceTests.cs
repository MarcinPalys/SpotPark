using SpotPark.Domain.Services;

namespace SpotPark.UnitTests.Domain;

public class GeoDistanceTests
{
    [Fact]
    public void SamePoint_IsZero()
    {
        Assert.Equal(0, GeoDistance.Kilometres(50.0614, 19.9366, 50.0614, 19.9366), precision: 6);
    }

    [Fact]
    public void KrakowToWarsaw_IsAbout252Km()
    {
        // Kraków Main Square → Warsaw Palace of Culture, great-circle ≈ 252 km.
        var km = GeoDistance.Kilometres(50.0617, 19.9373, 52.2318, 21.0060);
        Assert.InRange(km, 250, 254);
    }

    [Fact]
    public void IsSymmetric()
    {
        Assert.Equal(
            GeoDistance.Kilometres(50.06, 19.94, 50.08, 19.90),
            GeoDistance.Kilometres(50.08, 19.90, 50.06, 19.94),
            precision: 9);
    }
}
