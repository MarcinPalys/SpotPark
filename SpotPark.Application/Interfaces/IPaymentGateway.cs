using SpotPark.Domain.Enums;

namespace SpotPark.Application.Interfaces;

/// <summary>Data needed to start a payment with an external gateway. Amounts are in the smallest unit (grosz).</summary>
public record GatewayRegisterRequest(
    string SessionId,
    int AmountMinor,
    string Currency,
    string Description,
    string Email,
    string ReturnUrl,
    int TimeLimitMinutes);

public record GatewayRegistration(string RedirectUrl);

/// <summary>A payment notification whose signature has already been checked by the gateway.</summary>
public record GatewayNotification(string SessionId, int AmountMinor, string Currency, long OrderId);

/// <summary>Abstraction over a payment provider (Przelewy24, or a mock for development).</summary>
public interface IPaymentGateway
{
    PaymentMethod Method { get; }

    /// <summary>Registers the transaction and returns where to redirect the payer. Throws on gateway errors.</summary>
    Task<GatewayRegistration> RegisterAsync(GatewayRegisterRequest request, CancellationToken ct = default);

    /// <summary>Parses a raw notification body; returns null when it is malformed or its signature is invalid.</summary>
    GatewayNotification? ParseNotification(string body);

    /// <summary>Confirms the payment with the gateway. Until this succeeds the money is not transferred to the merchant.</summary>
    Task<bool> VerifyAsync(GatewayNotification notification, CancellationToken ct = default);
}
