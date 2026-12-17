import { Navigate, useLocation } from 'react-router-dom';
import { useAuth } from '../hooks/useAuth';
import BecomeOwnerPage from '../pages/BecomeOwnerPage';

/**
 * Logged-in users only; with role="Owner" a driver sees the "become an owner" page instead.
 * After logging in the user comes back to the page he wanted to open.
 */
export default function ProtectedRoute({ children, role }) {
  const { isAuthenticated, isOwner } = useAuth();
  const location = useLocation();

  if (!isAuthenticated) {
    return <Navigate to="/login" replace state={{ from: `${location.pathname}${location.search}` }} />;
  }
  if (role === 'Owner' && !isOwner) {
    return <BecomeOwnerPage />;
  }
  return children;
}
