import { createLocalStore } from './localStore';
import { reservationService, RESERVATION_STATUS } from './reservationService';
import { reviewService } from './reviewService';
import { loadOwnerBookings } from './ownerBookings';
import { formatRange, formatTime, shortDayLabel } from '../utils/time';

// Notifications — FRONTEND ONLY for now: the API has no notifications, so the app compares the
// user's reservations / bookings of his spots / reviews with the previous check (every minute
// while the site is open) and turns every change into a notification, saved per user in this browser.
//
// state per user: { initialized, items: [{ id, type, title, body, link, createdAt, read }],
//                   seen: { key: true }, reservations: { id: status }, bookings: [{ key, spotId, spotTitle, start, end }] }
const store = createLocalStore('spotpark.notifications', {});
const MAX_ITEMS = 60;
const FIRST_RUN_BOOKINGS = 5; // on the first check show only a few existing bookings
const DAY = 24 * 3600 * 1000;
const EMPTY = { initialized: false, items: [], seen: {}, reservations: {}, bookings: [] };

const money = (v) => `${Number(v).toLocaleString('pl-PL', { minimumFractionDigits: 2, maximumFractionDigits: 2 })} zł`;
const iso = (ms) => new Date(ms).toISOString();
const timeRange = (start, end) => `${shortDayLabel(start)}, ${formatTime(iso(start))}–${formatTime(iso(end))}`;

function save(userId, state) {
  store.set({ ...store.get(), [userId]: state });
}

export const notificationService = {
  subscribe: store.subscribe,
  getAll: store.get,
  forUser: (userId) => store.get()[userId] ?? EMPTY,

  markRead(userId, id) {
    const state = this.forUser(userId);
    save(userId, { ...state, items: state.items.map((n) => (n.id === id ? { ...n, read: true } : n)) });
  },

  markAllRead(userId) {
    const state = this.forUser(userId);
    save(userId, { ...state, items: state.items.map((n) => ({ ...n, read: true })) });
  },

  /** Checks for changes; returns the notifications added in this run (empty on the first run). */
  async refresh({ userId, isOwner }) {
    const prev = this.forUser(userId);
    const firstRun = !prev.initialized;
    const now = Date.now();
    const seen = { ...prev.seen };
    const added = [];
    const push = (key, data, { silent = false } = {}) => {
      if (seen[key]) return;
      seen[key] = true;
      if (silent) return;
      added.push({ id: key, read: false, createdAt: new Date().toISOString(), ...data });
    };

    // ---- the user's own reservations (as a driver) ----
    const reservations = await reservationService.getMy();
    const statuses = {};
    for (const r of reservations) {
      statuses[r.id] = r.status;
      const before = prev.reservations[r.id];
      const range = formatRange(r.startDate, r.endDate);
      const link = '/dashboard?tab=reservations';

      if (r.status === RESERVATION_STATUS.Pending && r.paymentDeadline && new Date(r.paymentDeadline).getTime() > now) {
        push(`pay-${r.id}`, {
          type: 'payment', link, title: 'Rezerwacja czeka na płatność',
          body: `${r.parkingSpotTitle} (${range}) — zapłać do ${formatTime(r.paymentDeadline)}, inaczej rezerwacja wygaśnie.`,
        });
      }
      if (r.status === RESERVATION_STATUS.Confirmed && before === RESERVATION_STATUS.Pending) {
        push(`paid-${r.id}`, { type: 'paid', link, title: 'Płatność przyjęta', body: `Rezerwacja ${r.parkingSpotTitle} (${range}) jest potwierdzona.` });
      }
      if (r.status === RESERVATION_STATUS.Cancelled && before != null && before !== RESERVATION_STATUS.Cancelled) {
        push(`cancel-${r.id}`, {
          type: 'cancelled', link, title: 'Rezerwacja anulowana',
          body: before === RESERVATION_STATUS.Pending
            ? `${r.parkingSpotTitle} (${range}) — nie opłacono jej w terminie.`
            : `${r.parkingSpotTitle} (${range}).`,
        });
      }
      const start = new Date(r.startDate).getTime();
      if (r.status === RESERVATION_STATUS.Confirmed && start > now && start - now < DAY) {
        push(`soon-${r.id}`, {
          type: 'soon', link: `/parking-spots/${r.parkingSpotId}`, title: 'Wjazd już wkrótce',
          body: `${r.parkingSpotTitle}: ${shortDayLabel(start).toLowerCase()} o ${formatTime(r.startDate)}. Pamiętaj o 10 minutach tolerancji przy wyjeździe.`,
        });
      }
    }

    // ---- bookings of the owner's spots (someone rented your spot) ----
    let bookings = prev.bookings;
    if (isOwner) {
      const { spots, stats } = await loadOwnerBookings(14);
      bookings = spots.flatMap((spot) => (stats[spot.id]?.booked ?? [])
        // ongoing periods start at "now" and would change every check — they were announced earlier
        .filter((b) => b.start > now + 60 * 1000)
        .map((b) => ({ key: `book-${spot.id}-${b.start}-${b.end}`, spotId: spot.id, spotTitle: spot.title, price: spot.pricePerHour, start: b.start, end: b.end })));

      bookings.forEach((b, i) => push(b.key, {
        type: 'booking', link: '/dashboard?tab=overview', title: 'Ktoś zarezerwował Twoje miejsce',
        body: `${b.spotTitle}: ${timeRange(b.start, b.end)} · ${money(((b.end - b.start) / 3600000) * b.price)} wypłaty.`,
      }, { silent: firstRun && i >= FIRST_RUN_BOOKINGS }));

      // A previously seen future booking that no longer exists (and is not covered by a merged one).
      for (const old of prev.bookings) {
        const stillThere = bookings.some((b) => b.spotId === old.spotId && b.start <= old.start && old.end <= b.end);
        if (!stillThere && old.start > now) {
          push(`unbook-${old.key}`, {
            type: 'cancelled', link: '/dashboard?tab=overview', title: 'Rezerwacja Twojego miejsca anulowana',
            body: `${old.spotTitle}: ${timeRange(old.start, old.end)} — termin znów jest wolny.`,
          });
        }
      }
    }

    // ---- reviews about the user (frontend-only reviews) ----
    for (const r of reviewService.getAll().users.filter((x) => x.targetUserId === userId)) {
      push(`review-${r.id}`, {
        type: 'review', link: '/dashboard?tab=profile',
        title: `Nowa opinia ${'★'.repeat(r.rating)}${'☆'.repeat(5 - r.rating)}`,
        body: `${r.authorName || 'Użytkownik'} ocenił Cię jako ${r.role === 'host' ? 'gospodarza' : 'kierowcę'}${r.comment ? `: „${r.comment}”` : '.'}`,
      });
    }

    const items = [...added, ...prev.items].slice(0, MAX_ITEMS);
    save(userId, { initialized: true, items, seen, reservations: statuses, bookings });
    return firstRun ? [] : added;
  },
};
