using Microsoft.Extensions.Options;
using SpotPark.Application.Common;
using SpotPark.Application.DTOs.Reservations;
using SpotPark.Application.Interfaces;
using SpotPark.Domain.Entities;
using SpotPark.Domain.Enums;
using SpotPark.Domain.Interfaces.Repositories;
using SpotPark.Domain.Services;

namespace SpotPark.Application.Services;

public class ReservationService : IReservationService
{
    private readonly IReservationRepository _reservationRepository;
    private readonly IParkingSpotRepository _parkingSpotRepository;
    private readonly IParkingSpotAvailabilityRepository _availabilityRepository;
    private readonly TimeProvider _timeProvider;
    private readonly PaymentOptions _paymentOptions;

    public ReservationService(
        IReservationRepository reservationRepository,
        IParkingSpotRepository parkingSpotRepository,
        IParkingSpotAvailabilityRepository availabilityRepository,
        TimeProvider timeProvider,
        IOptions<PaymentOptions> paymentOptions)
    {
        _reservationRepository = reservationRepository;
        _parkingSpotRepository = parkingSpotRepository;
        _availabilityRepository = availabilityRepository;
        _timeProvider = timeProvider;
        _paymentOptions = paymentOptions.Value;
    }

    public async Task<IEnumerable<ReservationResponse>> GetUserReservationsAsync(string userId)
    {
        var reservations = await _reservationRepository.GetByDriverAsync(userId);
        return reservations.Select(MapToResponse);
    }

    public async Task<ReservationResponse?> GetByIdAsync(int id, string userId)
    {
        var reservation = await _reservationRepository.GetByIdWithDetailsAsync(id);
        if (reservation == null || reservation.DriverId != userId) return null;
        return MapToResponse(reservation);
    }

    public async Task<(ReservationResponse? Reservation, string? Error)> CreateAsync(string driverId, CreateReservationRequest request)
    {
        var start = request.StartDate.ToUtc();
        var end = request.EndDate.ToUtc();

        if (start >= end)
            return (null, "Start date must be before end date");

        if (start < _timeProvider.GetUtcNow().UtcDateTime)
            return (null, "Start date cannot be in the past");

        var spot = await _parkingSpotRepository.GetByIdAsync(request.ParkingSpotId);
        if (spot == null) return (null, "Parking spot not found");
        if (!spot.IsAvailable) return (null, "Parking spot is not available");
        if (spot.OwnerId == driverId) return (null, "You cannot reserve your own parking spot");

        // The whole reservation must fall inside the owner's availability windows.
        var windows = await _availabilityRepository.GetBySpotAsync(request.ParkingSpotId, start, end);
        if (!TimeRangeCalculator.Covers(windows.Select(w => (w.StartDate, w.EndDate)), start, end))
            return (null, "Parking spot is not offered by the owner for the selected time");

        var conflicts = await _reservationRepository.GetActiveOverlappingAsync(request.ParkingSpotId, start, end);
        if (conflicts.Any())
            return (null, "Parking spot is already reserved for the selected dates");

        var hours = (decimal)(end - start).TotalHours;
        var totalCost = Math.Round(hours * spot.PricePerHour, 2);

        var reservation = new Reservation
        {
            DriverId = driverId,
            ParkingSpotId = request.ParkingSpotId,
            StartDate = start,
            EndDate = end,
            TotalCost = totalCost,
            // Holds the slot until paid; confirmed by PaymentService, cancelled automatically after the deadline.
            Status = ReservationStatus.Pending,
            PaymentDeadline = _timeProvider.GetUtcNow().UtcDateTime.AddMinutes(_paymentOptions.PaymentDeadlineMinutes)
        };

        await _reservationRepository.AddAsync(reservation);
        await _reservationRepository.SaveChangesAsync();

        reservation.ParkingSpot = spot;
        return (MapToResponse(reservation), null);
    }

    public async Task<bool> CancelAsync(int id, string userId)
    {
        var reservation = await _reservationRepository.GetByIdWithDetailsAsync(id);
        if (reservation == null || reservation.DriverId != userId) return false;
        if (reservation.Status is ReservationStatus.Cancelled or ReservationStatus.Completed) return false;

        reservation.Status = ReservationStatus.Cancelled;
        // An unfinished payment attempt is abandoned. Refunds of completed payments are not implemented yet.
        if (reservation.Payment is { Status: PaymentStatus.Pending } payment)
            payment.Status = PaymentStatus.Failed;
        await _reservationRepository.SaveChangesAsync();
        return true;
    }

    private static ReservationResponse MapToResponse(Reservation r) => new()
    {
        Id = r.Id,
        ParkingSpotId = r.ParkingSpotId,
        ParkingSpotTitle = r.ParkingSpot?.Title ?? string.Empty,
        ParkingSpotAddress = r.ParkingSpot?.Address ?? string.Empty,
        DriverId = r.DriverId,
        StartDate = r.StartDate,
        EndDate = r.EndDate,
        TotalCost = r.TotalCost,
        Status = r.Status,
        CreatedAt = r.CreatedAt,
        PaymentDeadline = r.PaymentDeadline,
        PaymentStatus = r.Payment?.Status
    };
}
