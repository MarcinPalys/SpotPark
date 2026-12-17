import { createContext } from 'react';

// Kept apart from AuthContext.jsx so that file exports only a component (React Fast Refresh rule).
export const AuthContext = createContext(null);

export const OWNER_ROLE = 'Owner';
