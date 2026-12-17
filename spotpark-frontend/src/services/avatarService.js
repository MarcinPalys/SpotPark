import { createLocalStore } from './localStore';

// Profile photos — FRONTEND ONLY for now: kept in this browser's localStorage, keyed by user id.
// The API has UserProfileResponse.profileImageUrl but no upload endpoint yet; when it exists,
// replace setAvatar/removeAvatar with API calls and read the URL from the profile.
const store = createLocalStore('spotpark.avatars', {});

export const avatarService = {
  subscribe: store.subscribe,
  getAll: store.get,
  get: (userId) => (userId ? store.get()[userId] ?? null : null),
  /** dataUrl = small square JPEG (see utils/image.js). Throws LocalStorageFullError when full. */
  set: (userId, dataUrl) => store.set({ ...store.get(), [userId]: dataUrl }),
  remove: (userId) => {
    const next = { ...store.get() };
    delete next[userId];
    store.set(next);
  },
};
