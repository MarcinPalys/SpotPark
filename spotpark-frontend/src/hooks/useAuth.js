import { useContext } from 'react';
import { AuthContext } from '../context/auth-context';

/**
 * { token, user: { id, email, firstName, roles[] } | null, isAuthenticated, isOwner,
 *   login, register, logout, becomeOwner }
 */
export function useAuth() {
  return useContext(AuthContext);
}
