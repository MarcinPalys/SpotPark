import { createLocalStore } from './localStore';

// Ratings — FRONTEND ONLY for now: kept in this browser's localStorage.
// The database already has a Reviews table (rating + comment per spot), but there is no API for it
// and no ratings between users. When the API exists, swap these functions for HTTP calls.
//
// spots: { id, spotId, reservationId, authorId, authorName, rating (1–5), comment, createdAt }
// users: { id, targetUserId, role: 'host' | 'driver', reservationId, authorId, authorName, rating, comment, createdAt }
const store = createLocalStore('spotpark.reviews', { spots: [], users: [] });

const newId = () => `${Date.now()}-${Math.random().toString(36).slice(2, 8)}`;

/** One review per author and reservation: a second one replaces the first. */
function upsert(list, review, sameAs) {
  const others = list.filter((r) => !sameAs(r));
  return [{ ...review, id: newId(), createdAt: new Date().toISOString() }, ...others];
}

export const reviewService = {
  subscribe: store.subscribe,
  getAll: store.get,

  addSpotReview: (review) => {
    const all = store.get();
    store.set({
      ...all,
      spots: upsert(all.spots, review, (r) => r.authorId === review.authorId && r.reservationId === review.reservationId && String(r.spotId) === String(review.spotId)),
    });
  },

  addUserReview: (review) => {
    const all = store.get();
    store.set({
      ...all,
      users: upsert(all.users, review, (r) => r.authorId === review.authorId && r.reservationId === review.reservationId && r.role === review.role),
    });
  },
};

/** { average, count } of a list of reviews (average rounded to 1 decimal, null when empty). */
export function summarize(reviews) {
  if (!reviews.length) return { average: null, count: 0 };
  const avg = reviews.reduce((sum, r) => sum + r.rating, 0) / reviews.length;
  return { average: Math.round(avg * 10) / 10, count: reviews.length };
}
