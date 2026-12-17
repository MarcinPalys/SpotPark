import api from './api';

export const RESERVATION_STATUS = { Pending: 0, Confirmed: 1, Cancelled: 2, Completed: 3 };

export const reservationService = {
  getMy: async () => {
    const res = await api.get('/reservations');
    return res.data;
  },
  getById: async (id) => {
    const res = await api.get(`/reservations/${id}`);
    return res.data;
  },
  /**
   * Body: { parkingSpotId, startDate, endDate } with ISO dates in UTC.
   * 201 with status 0 (Pending) and paymentDeadline; 400 with { error } when rejected.
   */
  create: async (data) => {
    const res = await api.post('/reservations', data);
    return res.data;
  },
  /** Allowed for Pending (0) and Confirmed (1). */
  cancel: async (id) => {
    await api.put(`/reservations/${id}/cancel`);
  },
};
