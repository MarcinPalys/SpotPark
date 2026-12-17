import api from './api';

// Availability windows: periods in which the owner rents the spot out.
// A reservation must fit completely inside a window (touching windows count as one).
const base = (spotId) => `/parking-spots/${spotId}/availability`;

export const availabilityService = {
  /** Owner's windows; from/to are optional ISO dates. */
  list: async (spotId, from, to) => {
    const res = await api.get(base(spotId), { params: { from, to } });
    return res.data;
  },
  /** Periods still free to book (windows minus reservations). Default 30 days, max 92. */
  freeSlots: async (spotId, from, to) => {
    const res = await api.get(`${base(spotId)}/free-slots`, { params: { from, to } });
    return res.data;
  },
  /** 409 when it overlaps an existing window, 400 when it ends in the past or is longer than a year. */
  add: async (spotId, startDate, endDate) => {
    const res = await api.post(base(spotId), { startDate, endDate });
    return res.data;
  },
  /** 409 when the window contains an upcoming reservation. */
  remove: async (spotId, windowId) => {
    await api.delete(`${base(spotId)}/${windowId}`);
  },
};
