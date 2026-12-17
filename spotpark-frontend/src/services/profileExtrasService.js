import { createLocalStore } from './localStore';

// Phone number and owner description — FRONTEND ONLY for now (the API profile has only
// firstName / lastName). Kept in this browser's localStorage, keyed by user id.
const store = createLocalStore('spotpark.profileExtras', {});

export const profileExtrasService = {
  subscribe: store.subscribe,
  getAll: store.get,
  get: (userId) => (userId ? store.get()[userId] ?? null : null),
  /** extras = { phone, bio } */
  set: (userId, extras) => store.set({ ...store.get(), [userId]: { ...store.get()[userId], ...extras } }),
};
