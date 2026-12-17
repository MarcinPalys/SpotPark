import { useMemo, useSyncExternalStore } from 'react';
import { avatarService } from '../services/avatarService';
import { reviewService, summarize } from '../services/reviewService';
import { profileExtrasService } from '../services/profileExtrasService';

/** { phone, bio } saved for a user in this browser, or null. */
export function useProfileExtras(userId) {
  const all = useSyncExternalStore(profileExtrasService.subscribe, profileExtrasService.getAll);
  return userId ? all[userId] ?? null : null;
}

/** Profile photo (data URL) of a user, or null. Re-renders when it changes. */
export function useAvatar(userId) {
  const all = useSyncExternalStore(avatarService.subscribe, avatarService.getAll);
  return userId ? all[userId] ?? null : null;
}

/** Reviews of a parking spot (newest first) + { average, count }. */
export function useSpotReviews(spotId) {
  const all = useSyncExternalStore(reviewService.subscribe, reviewService.getAll);
  return useMemo(() => {
    const list = all.spots
      .filter((r) => String(r.spotId) === String(spotId))
      .sort((a, b) => b.createdAt.localeCompare(a.createdAt));
    return { list, ...summarize(list) };
  }, [all, spotId]);
}

/** Ratings received by a user, split into host (as owner) and driver roles. */
export function useUserReviews(userId) {
  const all = useSyncExternalStore(reviewService.subscribe, reviewService.getAll);
  return useMemo(() => {
    const mine = all.users
      .filter((r) => r.targetUserId === userId)
      .sort((a, b) => b.createdAt.localeCompare(a.createdAt));
    const host = mine.filter((r) => r.role === 'host');
    const driver = mine.filter((r) => r.role === 'driver');
    return { host: { list: host, ...summarize(host) }, driver: { list: driver, ...summarize(driver) } };
  }, [all, userId]);
}

/** Everything the current user already rated, by reservation id. */
export function useMyReviews(authorId) {
  const all = useSyncExternalStore(reviewService.subscribe, reviewService.getAll);
  return useMemo(() => {
    const byReservation = {};
    for (const r of all.spots) if (r.authorId === authorId) (byReservation[r.reservationId] ??= {}).spot = r;
    for (const r of all.users) if (r.authorId === authorId) (byReservation[r.reservationId] ??= {})[r.role] = r;
    return byReservation;
  }, [all, authorId]);
}
