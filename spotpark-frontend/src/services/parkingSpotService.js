import api from './api';

export const parkingSpotService = {
  getAll: async () => {
    const res = await api.get('/parking-spots');
    return res.data;
  },
  getById: async (id) => {
    const res = await api.get(`/parking-spots/${id}`);
    return res.data;
  },
  /**
   * Spots that can be booked for the whole start–end period (ISO dates).
   * lat/lng/radius are optional, but lat and lng must be given together.
   */
  getAvailable: async ({ start, end, lat, lng, radius }) => {
    const params = { start, end };
    if (lat != null && lng != null) Object.assign(params, { lat, lng, radius });
    const res = await api.get('/parking-spots/available', { params });
    return res.data;
  },
  /** Owner only (403 otherwise). */
  getMy: async () => {
    const res = await api.get('/parking-spots/my');
    return res.data;
  },
  /** Owner only. 400 with { error, errors[] } for invalid data. */
  create: async (data) => {
    const res = await api.post('/parking-spots', data);
    return res.data;
  },
  /** Owner of the spot only. Body: title, description, address, pricePerHour, isAvailable. */
  update: async (id, data) => {
    const res = await api.put(`/parking-spots/${id}`, data);
    return res.data;
  },
  remove: async (id) => {
    await api.delete(`/parking-spots/${id}`);
  },
};
