import { useState } from 'react';
import { Link, useLocation, useNavigate } from 'react-router-dom';
import { useAuth } from '../hooks/useAuth';
import { getApiError } from '../utils/apiError';
import Icon from '../components/Icon';
import '../styles/auth.css';

const BENEFITS = [
  'Dodajesz własne miejsca i ustalasz cenę za godzinę',
  'Decydujesz, w jakich terminach miejsce jest dostępne',
  'Nadal możesz rezerwować miejsca jako kierowca',
];

/** Driver -> owner (POST /api/auth/become-owner). Also shown in place of owner-only pages. */
export default function BecomeOwnerPage() {
  const { becomeOwner, isOwner } = useAuth();
  const navigate = useNavigate();
  const location = useLocation();
  const [saving, setSaving] = useState(false);
  const [errors, setErrors] = useState([]);

  // When shown in place of an owner-only page, continue to that page afterwards.
  const target = location.pathname === '/zostan-wlascicielem' ? '/parking-spots/new' : `${location.pathname}${location.search}`;

  const confirm = async () => {
    setSaving(true);
    setErrors([]);
    try {
      await becomeOwner(); // stores the new token that contains the Owner role
      navigate(target, { replace: true });
    } catch (err) {
      setErrors(getApiError(err, 'Nie udało się zmienić typu konta.').messages);
    } finally {
      setSaving(false);
    }
  };

  if (isOwner) {
    return (
      <div className="auth-screen">
        <div className="auth-box auth-box-center">
          <span className="auth-big-icon"><Icon name="check" size={32} strokeWidth={2.4} /></span>
          <h1>Jesteś już właścicielem</h1>
          <div className="auth-actions">
            <Link to="/parking-spots/new" className="btn btn-primary auth-submit">Dodaj miejsce</Link>
            <Link to="/dashboard" className="btn btn-outline auth-secondary">Panel właściciela</Link>
          </div>
        </div>
      </div>
    );
  }

  return (
    <div className="auth-screen">
      <div className="auth-box">
        <span className="auth-big-icon"><Icon name="parking" size={30} /></span>
        <h1>Zostań właścicielem</h1>
        <p className="auth-lead">
          Dodawanie miejsc i panel właściciela są dostępne dla kont właściciela. Możesz zmienić typ konta jednym kliknięciem.
        </p>
        <ul className="owner-benefits">
          {BENEFITS.map((b) => (
            <li key={b}><span><Icon name="check" size={14} strokeWidth={2.6} /></span>{b}</li>
          ))}
        </ul>
        {errors.length > 0 && (
          <div className="auth-alert auth-alert-error" role="alert">
            <Icon name="info" size={18} />
            <ul>{errors.map((m) => <li key={m}>{m}</li>)}</ul>
          </div>
        )}
        <div className="auth-actions">
          <button type="button" className="btn btn-primary auth-submit" onClick={confirm} disabled={saving}>
            {saving ? 'Zmienianie…' : 'Zostań właścicielem'}
          </button>
          <Link to="/" className="btn btn-outline auth-secondary">Nie teraz</Link>
        </div>
      </div>
    </div>
  );
}
