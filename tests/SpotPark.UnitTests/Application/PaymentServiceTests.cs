using Microsoft.Extensions.Options;
using SpotPark.Application.Common;
using SpotPark.Application.DTOs.Reservations;
using SpotPark.Application.Interfaces;
using SpotPark.Application.Services;
using SpotPark.Domain.Entities;
using SpotPark.Domain.Enums;
using SpotPark.Infrastructure.Payments;
using SpotPark.UnitTests.TestDoubles;
using static SpotPark.UnitTests.TestTime;

namespace SpotPark.UnitTests.Application;

public class PaymentServiceTests
{
    private readonly InMemoryStore _store = new();
    private readonly MutableTimeProvider _clock = new(Now);
    private readonly IOptions<PaymentOptions> _options = Options.Create(new PaymentOptions
    {
        ReturnUrl = "http://localhost:5173/payments/return",
        PublicApiUrl = "http://api",
        PaymentDeadlineMinutes = 15
    });
    private readonly FakeIdentityService _identity = new();
    private readonly MockPaymentGateway _gateway;
    private readonly PaymentService _payments;
    private readonly ReservationService _reservations;
    private readonly ParkingSpot _spot;
    private readonly string _driverId;

    public PaymentServiceTests()
    {
        _gateway = new MockPaymentGateway(_options);
        _payments = new PaymentService(_store.Payments, _store.Reservations, _gateway, _identity, _options, _clock);
        _reservations = new ReservationService(_store.Reservations, _store.Spots, _store.Availability, _clock, _options, new PassThroughSpotLock());
        _spot = _store.AddSpot("owner", pricePerHour: 10m);
        _store.AddWindow(_spot.Id, T(2, 8), T(2, 20));
        _driverId = _identity.Seed("driver@test.pl", "Haslo123", true, Roles.Driver);
    }

    private async Task<Reservation> PendingReservation(int fromHour = 8, int toHour = 12)
    {
        var (response, error) = await _reservations.CreateAsync(_driverId,
            new CreateReservationRequest { ParkingSpotId = _spot.Id, StartDate = T(2, fromHour), EndDate = T(2, toHour) });
        Assert.Null(error);
        return _store.Reservations.Items.Single(r => r.Id == response!.Id);
    }

    [Fact]
    public async Task Start_CreatesPendingPaymentAndReturnsGatewayRedirect()
    {
        var reservation = await PendingReservation();

        var result = await _payments.StartAsync(reservation.Id, _driverId);

        Assert.True(result.Success);
        var payment = _store.Payments.Items.Single();
        Assert.Equal(40m, payment.Amount);
        Assert.Equal(PaymentStatus.Pending, payment.Status);
        Assert.Equal(PaymentMethod.Mock, payment.Method);
        Assert.StartsWith("http://api/api/payments/mock/checkout/SP-", result.Value!.RedirectUrl);
        Assert.Equal($"http://localhost:5173/payments/return?paymentId={payment.Id}", _gateway.GetReturnUrl(payment.SessionId));
    }

    [Fact]
    public async Task Start_ForSomeoneElsesReservation_IsNotFound()
    {
        var reservation = await PendingReservation();

        Assert.Equal(ServiceErrorType.NotFound, (await _payments.StartAsync(reservation.Id, "intruder")).ErrorType);
    }

    [Fact]
    public async Task Start_Retry_ReusesRowWithNewSession()
    {
        var reservation = await PendingReservation();
        await _payments.StartAsync(reservation.Id, _driverId);
        var firstSession = _store.Payments.Items.Single().SessionId;

        await _payments.StartAsync(reservation.Id, _driverId);

        Assert.Single(_store.Payments.Items);
        Assert.NotEqual(firstSession, _store.Payments.Items.Single().SessionId);
    }

    [Fact]
    public async Task Start_AfterDeadline_IsConflict()
    {
        var reservation = await PendingReservation();
        _clock.Advance(TimeSpan.FromMinutes(16));

        Assert.Equal(ServiceErrorType.Conflict, (await _payments.StartAsync(reservation.Id, _driverId)).ErrorType);
    }

    [Fact]
    public async Task Start_WhenGatewayIsDown_IsUnavailableAndPaymentFailed()
    {
        var reservation = await PendingReservation();
        var payments = new PaymentService(_store.Payments, _store.Reservations, new FailingGateway(), _identity, _options, _clock);

        var result = await payments.StartAsync(reservation.Id, _driverId);

        Assert.Equal(ServiceErrorType.Unavailable, result.ErrorType);
        Assert.Equal(PaymentStatus.Failed, _store.Payments.Items.Single().Status);
    }

    [Fact]
    public async Task ValidNotification_CompletesPaymentAndConfirmsReservation()
    {
        var reservation = await PendingReservation();
        await _payments.StartAsync(reservation.Id, _driverId);
        var payment = _store.Payments.Items.Single();

        var result = await _payments.HandleNotificationAsync(_gateway.SimulatePayment(payment.SessionId)!.Value.NotificationBody);

        Assert.True(result.Success);
        Assert.Equal(PaymentStatus.Completed, payment.Status);
        Assert.Equal(Now, payment.PaidAt);
        Assert.NotNull(payment.TransactionId);
        Assert.Equal(ReservationStatus.Confirmed, reservation.Status);
        Assert.Null(reservation.PaymentDeadline);
    }

    [Fact]
    public async Task RepeatedNotification_IsIdempotent()
    {
        var reservation = await PendingReservation();
        await _payments.StartAsync(reservation.Id, _driverId);
        var body = _gateway.SimulatePayment(_store.Payments.Items.Single().SessionId)!.Value.NotificationBody;

        await _payments.HandleNotificationAsync(body);
        var second = await _payments.HandleNotificationAsync(body);

        Assert.True(second.Success);
        Assert.Equal(ServiceErrorType.Conflict, (await _payments.StartAsync(reservation.Id, _driverId)).ErrorType);
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("{\"SessionId\":\"SP-1-x\",\"Amount\":4000,\"Currency\":\"PLN\",\"OrderId\":1,\"Sign\":\"forged\"}")]
    public async Task ForgedNotification_IsRejected(string body)
    {
        Assert.Equal(ServiceErrorType.Validation, (await _payments.HandleNotificationAsync(body)).ErrorType);
    }

    [Fact]
    public async Task NotificationWithTamperedAmount_IsRejected()
    {
        var reservation = await PendingReservation();
        await _payments.StartAsync(reservation.Id, _driverId);
        var body = _gateway.SimulatePayment(_store.Payments.Items.Single().SessionId)!.Value.NotificationBody;

        var result = await _payments.HandleNotificationAsync(body.Replace("\"Amount\":4000", "\"Amount\":1"));

        Assert.Equal(ServiceErrorType.Validation, result.ErrorType);
        Assert.Equal(ReservationStatus.Pending, reservation.Status);
    }

    [Fact]
    public async Task PaymentOfSupersededSession_IsNotVerified()
    {
        var reservation = await PendingReservation();
        await _payments.StartAsync(reservation.Id, _driverId);
        var oldSession = _store.Payments.Items.Single().SessionId;
        await _payments.StartAsync(reservation.Id, _driverId); // retry → new session

        var result = await _payments.HandleNotificationAsync(_gateway.SimulatePayment(oldSession)!.Value.NotificationBody);

        Assert.Equal(ServiceErrorType.NotFound, result.ErrorType);
        Assert.Equal(PaymentStatus.Pending, _store.Payments.Items.Single().Status);
    }

    [Fact]
    public async Task Expiry_RespectsGracePeriod_ThenCancelsAndFreesSlot()
    {
        var reservation = await PendingReservation(14, 16);
        await _payments.StartAsync(reservation.Id, _driverId);
        var payment = _store.Payments.Items.Single();

        _clock.UtcNow = Now.AddMinutes(17); // deadline 15 min passed, inside 5 min grace
        Assert.Equal(0, await _payments.ExpireUnpaidReservationsAsync());

        _clock.UtcNow = Now.AddMinutes(21);
        Assert.Equal(1, await _payments.ExpireUnpaidReservationsAsync());
        Assert.Equal(ReservationStatus.Cancelled, reservation.Status);
        Assert.Equal(PaymentStatus.Failed, payment.Status);

        var (another, error) = await _reservations.CreateAsync("driver2",
            new CreateReservationRequest { ParkingSpotId = _spot.Id, StartDate = T(2, 14), EndDate = T(2, 16) });
        Assert.Null(error);
        Assert.NotNull(another);
    }

    [Fact]
    public async Task LatePaymentForCancelledReservation_IsNotVerified()
    {
        var reservation = await PendingReservation();
        await _payments.StartAsync(reservation.Id, _driverId);
        var payment = _store.Payments.Items.Single();
        _clock.UtcNow = Now.AddMinutes(30);
        await _payments.ExpireUnpaidReservationsAsync();

        var result = await _payments.HandleNotificationAsync(_gateway.SimulatePayment(payment.SessionId)!.Value.NotificationBody);

        Assert.Equal(ServiceErrorType.Conflict, result.ErrorType);
        Assert.Equal(PaymentStatus.Failed, payment.Status);
        Assert.Equal(ReservationStatus.Cancelled, reservation.Status);
    }

    [Fact]
    public async Task Get_ReturnsStatusOnlyToTheDriver()
    {
        var reservation = await PendingReservation();
        var started = await _payments.StartAsync(reservation.Id, _driverId);

        Assert.True((await _payments.GetAsync(started.Value!.Id, _driverId)).Success);
        Assert.Equal(ServiceErrorType.NotFound, (await _payments.GetAsync(started.Value.Id, "intruder")).ErrorType);
    }

    private sealed class FailingGateway : IPaymentGateway
    {
        public PaymentMethod Method => PaymentMethod.Przelewy24;
        public Task<GatewayRegistration> RegisterAsync(GatewayRegisterRequest request, CancellationToken ct = default) =>
            throw new HttpRequestException("gateway down");
        public GatewayNotification? ParseNotification(string body) => null;
        public Task<bool> VerifyAsync(GatewayNotification notification, CancellationToken ct = default) =>
            throw new HttpRequestException("gateway down");
    }
}
