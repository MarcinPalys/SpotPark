import api from './api';

export const authService = {
  /** 200 with token + roles; throws 401 (wrong credentials) or 403 (e-mail not confirmed). */
  login: async (email, password) => {
    const res = await api.post('/auth/login', { email, password });
    return res.data;
  },
  /**
   * accountType: "Driver" (default) or "Owner".
   * 200 with requiresEmailConfirmation: true and no token; throws 400 / 409 with errors[].
   */
  register: async ({ email, password, firstName, lastName, accountType }) => {
    const res = await api.post('/auth/register', { email, password, firstName, lastName, accountType });
    return res.data;
  },
  /** Always 200 with the same message (does not reveal whether the e-mail has an account). */
  resendConfirmation: async (email) => {
    const res = await api.post('/auth/resend-confirmation', { email });
    return res.data;
  },
  /**
   * NOT IN THE API YET — expected endpoint (to be added by the backend):
   * POST /api/auth/change-password { currentPassword, newPassword } -> 200 / 400 { errors[] }.
   * Until then the call fails with 404/405 and the profile page says so.
   */
  changePassword: async (currentPassword, newPassword) => {
    const res = await api.post('/auth/change-password', { currentPassword, newPassword });
    return res.data;
  },
  /** Logged-in driver -> owner. Returns a NEW token that contains the Owner role. */
  becomeOwner: async () => {
    const res = await api.post('/auth/become-owner');
    return res.data;
  },
};
