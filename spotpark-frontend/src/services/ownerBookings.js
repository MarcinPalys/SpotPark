import { parkingSpotService } from './parkingSpotService';
import { availabilityService } from './availabilityService';
import { mergeIntervals, subtractIntervals, toIntervals, totalMs } from '../utils/intervals';

// There is no API with the reservations of an owner's spots yet, so booked periods are derived:
// availability windows minus free slots = time taken by reservations (next `days` days).
const HOUR = 3600 * 1000;
// The backend computes free slots from its own "now" (a few ms later), which leaves tiny gaps;
// real reservations last at least 30 minutes.
const MIN_BOOKING_MS = 5 * 60 * 1000;

/** { spots, stats: { [spotId]: { offeredMs, booked: [{start,end}] } | null }, loadedAt } */
export async function loadOwnerBookings(days = 30) {
  const spots = await parkingSpotService.getMy();
  const from = Date.now();
  const to = from + days * 24 * HOUR;
  const fromIso = new Date(from).toISOString();
  const toIso = new Date(to).toISOString();

  const perSpot = await Promise.all(spots.map(async (spot) => {
    try {
      const [windows, free] = await Promise.all([
        availabilityService.list(spot.id, fromIso, toIso),
        availabilityService.freeSlots(spot.id, fromIso, toIso),
      ]);
      const offered = mergeIntervals(toIntervals(windows, from, to));
      const booked = subtractIntervals(offered, mergeIntervals(toIntervals(free, from, to)))
        .filter((b) => b.end - b.start >= MIN_BOOKING_MS);
      return [spot.id, { offeredMs: totalMs(offered), booked }];
    } catch {
      return [spot.id, null];
    }
  }));
  return { spots, stats: Object.fromEntries(perSpot), loadedAt: from };
}
