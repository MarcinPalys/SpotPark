namespace SpotPark.Domain.Enums;

public enum PaymentMethod
{
    Przelewy24,
    Card,

    /// <summary>Simulated gateway for local development (no real money).</summary>
    Mock
}
