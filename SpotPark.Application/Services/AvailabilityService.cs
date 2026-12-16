using SpotPark.Application.Common;
using SpotPark.Application.DTOs.Availability;
using SpotPark.Application.Interfaces;
using SpotPark.Domain.Entities;
using SpotPark.Domain.Exceptions;
using SpotPark.Domain.Interfaces.Repositories;
using SpotPark.Domain.Services;

namespace SpotPark.Application.Services;

public class AvailabilityService : IAvailabilityService
{
    public static readonly TimeSpan MaxWindowLength = TimeSpan.FromDays(366);
    public static readonly TimeSpan DefaultFreeSlotsRange = TimeSpan.FromDays(30);
    public static readonly TimeSpan MaxFreeSlotsRange = TimeSpan.FromDays(92);

    private readonly IParkingSpotAvailabilityRepository _availabilityRepository;
    private readonly IParkingSpotRepository _parkingSpotRepository;
    private readonly IReservationRepository _reservationRepository;
    private readonly TimeProvider _timeProvider;
    private readonly IParkingSpotLock _spotLock;

    public AvailabilityService(
        IParkingSpotAvailabilityRepository availabilityRepository,
        IParkingSpotRepository parkingSpotRepository,
        IReservationRepository reservationRepository,
        TimeProvider timeProvider,
        IParkingSpotLock spotLock)
    {
        _availabilityRepository = availabilityRepository;
        _parkingSpotRepository = parkingSpotRepository;
        _reservationRepository = reservationRepository;
        _timeProvider = timeProvider;
        _spotLock = spotLock;
    }

    private DateTime UtcNow => _timeProvider.GetUtcNow().UtcDateTime;

    public async Task<ServiceResult<IEnumerable<AvailabilityResponse>>> GetWindowsAsync(int parkingSpotId, DateTime? from, DateTime? to)
    {
        var fromUtc = from?.ToUtc();
        var toUtc = to?.ToUtc();
        if (fromUtc.HasValue && toUtc.HasValue && fromUtc >= toUtc)
            return ServiceResult<IEnumerable<AvailabilityResponse>>.Invalid("'from' must be before 'to'");

        if (await _parkingSpotRepository.GetByIdAsync(parkingSpotId) == null)
            return ServiceResult<IEnumerable<AvailabilityResponse>>.NotFound("Parking spot not found");

        var windows = await _availabilityRepository.GetBySpotAsync(parkingSpotId, fromUtc, toUtc);
        return ServiceResult<IEnumerable<AvailabilityResponse>>.Ok(windows.Select(MapToResponse).ToList());
    }

    public async Task<ServiceResult<IEnumerable<TimeSlotResponse>>> GetFreeSlotsAsync(int parkingSpotId, DateTime? from, DateTime? to)
    {
        var now = UtcNow;
        var fromUtc = from?.ToUtc() ?? now;
        if (fromUtc < now) fromUtc = now; // past time can no longer be booked
        var toUtc = to?.ToUtc() ?? fromUtc + DefaultFreeSlotsRange;

        if (fromUtc >= toUtc)
            return ServiceResult<IEnumerable<TimeSlotResponse>>.Invalid("'to' must be in the future and after 'from'");
        if (toUtc - fromUtc > MaxFreeSlotsRange)
            return ServiceResult<IEnumerable<TimeSlotResponse>>.Invalid($"Range cannot exceed {MaxFreeSlotsRange.TotalDays} days");

        var spot = await _parkingSpotRepository.GetByIdAsync(parkingSpotId);
        if (spot == null)
            return ServiceResult<IEnumerable<TimeSlotResponse>>.NotFound("Parking spot not found");
        if (!spot.IsAvailable)
            return ServiceResult<IEnumerable<TimeSlotResponse>>.Ok([]);

        var windows = await _availabilityRepository.GetBySpotAsync(parkingSpotId, fromUtc, toUtc);
        var reservations = await _reservationRepository.GetActiveOverlappingAsync(parkingSpotId, fromUtc, toUtc);

        var free = TimeRangeCalculator.Subtract(
            windows.Select(w => (w.StartDate, w.EndDate)),
            reservations.Select(r => (r.StartDate, r.EndDate)),
            fromUtc,
            toUtc);

        return ServiceResult<IEnumerable<TimeSlotResponse>>.Ok(
            free.Select(s => new TimeSlotResponse { StartDate = s.Start, EndDate = s.End }).ToList());
    }

    public async Task<ServiceResult<AvailabilityResponse>> AddAsync(int parkingSpotId, string ownerId, CreateAvailabilityRequest request)
    {
        var start = request.StartDate.ToUtc();
        var end = request.EndDate.ToUtc();

        if (start >= end)
            return ServiceResult<AvailabilityResponse>.Invalid("Start date must be before end date");
        if (end <= UtcNow)
            return ServiceResult<AvailabilityResponse>.Invalid("Availability window cannot end in the past");
        if (end - start > MaxWindowLength)
            return ServiceResult<AvailabilityResponse>.Invalid($"Availability window cannot be longer than {MaxWindowLength.TotalDays} days");

        return await _spotLock.RunExclusiveAsync(parkingSpotId, () => AddLockedAsync(parkingSpotId, ownerId, start, end));
    }

    private async Task<ServiceResult<AvailabilityResponse>> AddLockedAsync(int parkingSpotId, string ownerId, DateTime start, DateTime end)
    {
        var spot = await _parkingSpotRepository.GetByIdAsync(parkingSpotId);
        if (spot == null || spot.OwnerId != ownerId)
            return ServiceResult<AvailabilityResponse>.NotFound("Parking spot not found");

        if (await _availabilityRepository.HasOverlapAsync(parkingSpotId, start, end))
            return ServiceResult<AvailabilityResponse>.Conflict("Availability window overlaps an existing one");

        var window = new ParkingSpotAvailability
        {
            ParkingSpotId = parkingSpotId,
            StartDate = start,
            EndDate = end
        };

        await _availabilityRepository.AddAsync(window);
        try
        {
            await _availabilityRepository.SaveChangesAsync();
        }
        catch (OverlapConflictException)
        {
            return ServiceResult<AvailabilityResponse>.Conflict("Availability window overlaps an existing one");
        }

        return ServiceResult<AvailabilityResponse>.Ok(MapToResponse(window));
    }

    public Task<ServiceResult<bool>> DeleteAsync(int parkingSpotId, int availabilityId, string ownerId) =>
        // Under the spot lock, so a booking cannot slip into the window while it is being removed.
        _spotLock.RunExclusiveAsync(parkingSpotId, () => DeleteLockedAsync(parkingSpotId, availabilityId, ownerId));

    private async Task<ServiceResult<bool>> DeleteLockedAsync(int parkingSpotId, int availabilityId, string ownerId)
    {
        var spot = await _parkingSpotRepository.GetByIdAsync(parkingSpotId);
        if (spot == null || spot.OwnerId != ownerId)
            return ServiceResult<bool>.NotFound("Parking spot not found");

        var window = await _availabilityRepository.GetByIdAsync(availabilityId);
        if (window == null || window.ParkingSpotId != parkingSpotId)
            return ServiceResult<bool>.NotFound("Availability window not found");

        // Windows never overlap, so removing one would leave any reservation inside it uncovered.
        var reservations = await _reservationRepository.GetActiveOverlappingAsync(parkingSpotId, window.StartDate, window.EndDate);
        if (reservations.Any(r => r.EndDate > UtcNow))
            return ServiceResult<bool>.Conflict("Availability window has upcoming reservations and cannot be removed");

        _availabilityRepository.Delete(window);
        await _availabilityRepository.SaveChangesAsync();
        return ServiceResult<bool>.Ok(true);
    }

    private static AvailabilityResponse MapToResponse(ParkingSpotAvailability a) => new()
    {
        Id = a.Id,
        ParkingSpotId = a.ParkingSpotId,
        StartDate = a.StartDate,
        EndDate = a.EndDate
    };
}
