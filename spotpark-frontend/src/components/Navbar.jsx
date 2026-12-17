import { useState } from 'react';
import { Link, useLocation, useNavigate } from 'react-router-dom';
import { useAuth } from '../hooks/useAuth';
import Icon from './Icon';
import Avatar from './Avatar';
import NotificationBell from './NotificationBell';
import logo from '../assets/logo-header.png';

export default function Navbar() {
  const { isAuthenticated, isOwner, user, logout } = useAuth();

  // "Panel właściciela" only for owners; a driver sees his reservations instead.
  const tabs = [
    { to: '/', icon: 'search', label: 'Szukaj miejsca' },
    isOwner && { to: '/dashboard', icon: 'user', label: 'Panel właściciela' },
    isAuthenticated && !isOwner && { to: '/dashboard', icon: 'calendar', label: 'Moje rezerwacje' },
    { to: '/regulamin', icon: 'document', label: 'Regulamin' },
  ].filter(Boolean);
  const navigate = useNavigate();
  const location = useLocation();
  const [menuOpen, setMenuOpen] = useState(false);
  const [prevKey, setPrevKey] = useState(location.key);

  // Close the mobile menu after navigating.
  if (location.key !== prevKey) {
    setPrevKey(location.key);
    setMenuOpen(false);
  }

  const handleLogout = () => {
    logout();
    navigate('/');
  };

  const isTabActive = (tab) => location.pathname === tab.to;

  return (
    <nav className="navbar">
      <div className="container navbar-inner">
        <Link to="/" className="navbar-brand" aria-label="SpotPark – strona główna">
          <img src={logo} alt="SpotPark" className="navbar-logo" width="492" height="160" />
        </Link>

        <div className={`navbar-menu${menuOpen ? ' navbar-menu-open' : ''}`}>
          <div className="nav-tabs">
            {tabs.map((tab) => (
              <Link
                key={tab.label}
                to={tab.to}
                className={`nav-tab${isTabActive(tab) ? ' nav-tab-active' : ''}`}
              >
                <Icon name={tab.icon} size={20} />
                {tab.label}
              </Link>
            ))}
          </div>

          <div className="nav-actions">
            {isAuthenticated ? (
              <>
                <NotificationBell userId={user?.id} isOwner={isOwner} />
                <Link to="/dashboard?tab=profile" className="nav-user" title={user?.email ?? ''}>
                  <Avatar userId={user?.id} name={user?.firstName || user?.email} size={26} /> {user?.firstName || 'Moje konto'}
                  <em>{isOwner ? 'Właściciel' : 'Kierowca'}</em>
                </Link>
                <button onClick={handleLogout} className="btn btn-ghost">Wyloguj</button>
                {isOwner ? (
                  <Link to="/parking-spots/new" className="btn btn-primary nav-cta">
                    <Icon name="plus" size={18} strokeWidth={2.2} /> Dodaj miejsce
                  </Link>
                ) : (
                  <Link to="/zostan-wlascicielem" className="btn btn-primary nav-cta">
                    <Icon name="parking" size={18} /> Zostań właścicielem
                  </Link>
                )}
              </>
            ) : (
              <>
                <Link to="/login" className="btn btn-outline nav-login">
                  <Icon name="user" size={18} /> Zaloguj się
                </Link>
                <Link to="/register" className="btn btn-primary nav-cta">Załóż konto</Link>
              </>
            )}
          </div>
        </div>

        <button
          className="navbar-toggle"
          onClick={() => setMenuOpen((o) => !o)}
          aria-label={menuOpen ? 'Zamknij menu' : 'Otwórz menu'}
          aria-expanded={menuOpen}
        >
          <Icon name={menuOpen ? 'close' : 'menu'} size={22} />
        </button>
      </div>
    </nav>
  );
}
