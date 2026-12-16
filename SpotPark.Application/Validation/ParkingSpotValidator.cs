using SpotPark.Domain.Entities;

namespace SpotPark.Application.Validation;

/// <summary>Rules for parking spot data. The same limits are enforced by database constraints.</summary>
public static class ParkingSpotValidator
{
    public static List<string> Validate(string? title, string? description, string? address, decimal pricePerHour,
        double? latitude = null, double? longitude = null)
    {
        var errors = new List<string>();

        var t = title?.Trim() ?? string.Empty;
        if (t.Length == 0) errors.Add("Tytuł jest wymagany.");
        else if (t.Length > ParkingSpot.TitleMaxLength) errors.Add($"Tytuł może mieć najwyżej {ParkingSpot.TitleMaxLength} znaków.");

        var a = address?.Trim() ?? string.Empty;
        if (a.Length == 0) errors.Add("Adres jest wymagany.");
        else if (a.Length > ParkingSpot.AddressMaxLength) errors.Add($"Adres może mieć najwyżej {ParkingSpot.AddressMaxLength} znaków.");

        if ((description?.Trim().Length ?? 0) > ParkingSpot.DescriptionMaxLength)
            errors.Add($"Opis może mieć najwyżej {ParkingSpot.DescriptionMaxLength} znaków.");

        if (pricePerHour <= 0)
            errors.Add("Cena za godzinę musi być większa od zera.");
        else if (pricePerHour > ParkingSpot.MaxPricePerHour)
            errors.Add($"Cena za godzinę może wynosić najwyżej {ParkingSpot.MaxPricePerHour:0} zł.");
        else if (decimal.Round(pricePerHour, 2) != pricePerHour)
            errors.Add("Cena może mieć najwyżej dwa miejsca po przecinku.");

        if (latitude is { } lat && (double.IsNaN(lat) || lat is < -90 or > 90))
            errors.Add("Szerokość geograficzna musi być w zakresie od -90 do 90.");
        if (longitude is { } lng && (double.IsNaN(lng) || lng is < -180 or > 180))
            errors.Add("Długość geograficzna musi być w zakresie od -180 do 180.");
        if (latitude == 0 && longitude == 0)
            errors.Add("Wskaż lokalizację miejsca na mapie.");

        return errors;
    }
}
