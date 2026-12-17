import api from './api';

export const PAYMENT_STATUS = { Pending: 0, Completed: 1, Failed: 2, Refunded: 3 };

export const paymentService = {
  /** Starts paying a pending reservation; redirect the user to the returned redirectUrl. */
  start: async (reservationId) => {
    const res = await api.post('/payments', { reservationId });
    return res.data;
  },
  /** { status, reservationStatus, amount, … } — used on the /payments/return page. */
  get: async (paymentId) => {
    const res = await api.get(`/payments/${paymentId}`);
    return res.data;
  },
};
