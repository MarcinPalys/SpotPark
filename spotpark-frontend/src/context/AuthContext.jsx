import { useCallback, useMemo, useState } from 'react';
import { authService } from '../services/authService';
import { decodeToken, isTokenExpired } from '../utils/jwt';
import { AuthContext, OWNER_ROLE } from './auth-context';

const TOKEN_KEY = 'token';
const ROLES_KEY = 'roles';

function clearStorage() {
  try {
    localStorage.removeItem(TOKEN_KEY);
    localStorage.removeItem(ROLES_KEY);
  } catch {
    // ignore
  }
}

/** Restores the session saved in localStorage; drops it when the token has expired. */
function readSession() {
  try {
    const token = localStorage.getItem(TOKEN_KEY);
    if (!token) return null;
    const decoded = decodeToken(token);
    if (!decoded || isTokenExpired(decoded)) {
      clearStorage();
      return null;
    }
    const storedRoles = JSON.parse(localStorage.getItem(ROLES_KEY) ?? 'null');
    return buildSession(token, Array.isArray(storedRoles) && storedRoles.length ? storedRoles : decoded.roles, decoded);
  } catch {
    return null;
  }
}

function buildSession(token, roles, decoded = decodeToken(token)) {
  return {
    token,
    user: {
      id: decoded?.id ?? null,
      email: decoded?.email ?? null,
      firstName: decoded?.firstName ?? null,
      roles: roles?.length ? roles : decoded?.roles ?? [],
    },
  };
}

export function AuthProvider({ children }) {
  const [session, setSession] = useState(readSession);

  /** Saves the token and the roles that came with it (login / become-owner). */
  const startSession = useCallback((token, roles) => {
    const next = buildSession(token, roles);
    localStorage.setItem(TOKEN_KEY, token);
    localStorage.setItem(ROLES_KEY, JSON.stringify(next.user.roles));
    setSession(next);
    return next;
  }, []);

  /** Throws the axios error for 401 / 403 so the login page can react to it. */
  const login = useCallback(async (email, password) => {
    const data = await authService.login(email, password);
    if (data.token) startSession(data.token, data.roles);
    return data;
  }, [startSession]);

  /** Registration never logs in: the account has to be confirmed by e-mail first. */
  const register = useCallback((formData) => authService.register(formData), []);

  /** Adds the Owner role; the backend returns a new token that contains it. */
  const becomeOwner = useCallback(async () => {
    const data = await authService.becomeOwner();
    if (data.token) startSession(data.token, data.roles);
    return data;
  }, [startSession]);

  const logout = useCallback(() => {
    clearStorage();
    setSession(null);
  }, []);

  const value = useMemo(() => ({
    token: session?.token ?? null,
    user: session?.user ?? null,
    isAuthenticated: Boolean(session),
    isOwner: Boolean(session?.user.roles.includes(OWNER_ROLE)),
    login,
    register,
    becomeOwner,
    logout,
  }), [session, login, register, becomeOwner, logout]);

  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>;
}
