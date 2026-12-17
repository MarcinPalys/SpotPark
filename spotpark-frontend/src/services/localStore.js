// Small observable store kept in localStorage (frontend-only features without a backend API yet).
// Works with React's useSyncExternalStore: get() returns the same object until it changes.
export class LocalStorageFullError extends Error {}

export function createLocalStore(key, fallback) {
  let cache;
  let loaded = false;
  const listeners = new Set();

  const get = () => {
    if (!loaded) {
      try {
        cache = JSON.parse(localStorage.getItem(key) ?? 'null') ?? fallback;
      } catch {
        cache = fallback;
      }
      loaded = true;
    }
    return cache;
  };

  const set = (value) => {
    try {
      localStorage.setItem(key, JSON.stringify(value));
    } catch (err) {
      if (err?.name === 'QuotaExceededError') throw new LocalStorageFullError('Browser storage is full');
      throw err;
    }
    cache = value;
    loaded = true;
    listeners.forEach((l) => l());
  };

  const subscribe = (listener) => {
    listeners.add(listener);
    // Changes made in another tab of the same browser.
    const onStorage = (e) => {
      if (e.key === key) {
        loaded = false;
        listener();
      }
    };
    window.addEventListener('storage', onStorage);
    return () => {
      listeners.delete(listener);
      window.removeEventListener('storage', onStorage);
    };
  };

  return { get, set, subscribe };
}
