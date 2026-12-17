import { useState } from 'react';
import { Link } from 'react-router-dom';
import { useAuth } from '../hooks/useAuth';
import { authService } from '../services/authService';
import { getApiError } from '../utils/apiError';
import Icon from '../components/Icon';
import '../styles/auth.css';

const ACCOUNT_TYPES = [
  { key: 'Driver', icon: 'car', title: 'Kierowca', text: 'Szukam i rezerwuję miejsca parkingowe' },
  { key: 'Owner', icon: 'parking', title: 'Właściciel', text: 'Rezerwuję i wynajmuję własne miejsca' },
];

// Same rules as the backend (it validates again and returns Polish messages).
const PASSWORD_RULES = [
  { label: 'min. 8 znaków', test: (p) => p.length >= 8 },
  { label: 'cyfra', test: (p) => /\d/.test(p) },
  { label: 'mała litera', test: (p) => /\p{Ll}/u.test(p) },
  { label: 'wielka litera', test: (p) => /\p{Lu}/u.test(p) },
];

export default function RegisterPage() {
  const { register } = useAuth();
  const [form, setForm] = useState({ firstName: '', lastName: '', email: '', password: '', accountType: 'Driver' });
  const [errors, setErrors] = useState([]);
  const [loading, setLoading] = useState(false);
  const [created, setCreated] = useState(null); // { message, email, needsConfirmation }
  const [resendMessage, setResendMessage] = useState('');

  const handleChange = (e) => setForm({ ...form, [e.target.name]: e.target.value });

  const handleSubmit = async (e) => {
    e.preventDefault();
    setErrors([]);
    setLoading(true);
    try {
      const data = await register({ ...form, email: form.email.trim() });
      // No token: the account must be activated with the link from the e-mail. Do not log in or redirect.
      setCreated({
        email: form.email.trim(),
        needsConfirmation: data.requiresEmailConfirmation || !data.token,
        message: data.message || 'Konto zostało utworzone. Sprawdź skrzynkę e-mail i kliknij link aktywacyjny.',
      });
    } catch (err) {
      setErrors(getApiError(err, 'Nie udało się utworzyć konta.').messages);
    } finally {
      setLoading(false);
    }
  };

  const resend = async () => {
    try {
      const data = await authService.resendConfirmation(created.email);
      setResendMessage(data.message || 'Wysłaliśmy nowy link aktywacyjny.');
    } catch (err) {
      setResendMessage(getApiError(err).messages[0]);
    }
  };

  if (created) {
    return (
      <div className="auth-screen">
        <div className="auth-box auth-box-center">
          <span className="auth-big-icon"><Icon name="check" size={32} strokeWidth={2.4} /></span>
          <h1>Sprawdź skrzynkę e-mail</h1>
          <p className="auth-lead">{created.message}</p>
          {created.needsConfirmation && (
            <p className="auth-note">
              Link wysłaliśmy na <strong>{created.email}</strong>. Po kliknięciu wrócisz na stronę logowania.
            </p>
          )}
          {resendMessage && (
            <div className="auth-alert auth-alert-success"><Icon name="check" size={18} /><span>{resendMessage}</span></div>
          )}
          <div className="auth-actions">
            <Link to="/login" className="btn btn-primary auth-submit">Przejdź do logowania</Link>
            {created.needsConfirmation && (
              <button type="button" className="btn btn-outline auth-secondary" onClick={resend}>Wyślij link ponownie</button>
            )}
          </div>
        </div>
      </div>
    );
  }

  return (
    <div className="auth-screen">
      <div className="auth-box auth-box-wide">
        <img src="/favicon.png" alt="" className="auth-logo" width="56" height="56" />
        <h1>Załóż konto</h1>
        <p className="auth-lead">Dołącz do SpotPark — parkuj albo zarabiaj na wolnym miejscu.</p>

        {errors.length > 0 && (
          <div className="auth-alert auth-alert-error" role="alert">
            <Icon name="info" size={18} />
            <ul>{errors.map((m) => <li key={m}>{m}</li>)}</ul>
          </div>
        )}

        <form onSubmit={handleSubmit} className="auth-form-v2">
          <div className="auth-field">
            <span>Typ konta</span>
            <div className="account-types" role="radiogroup" aria-label="Typ konta">
              {ACCOUNT_TYPES.map((t) => (
                <label key={t.key} className={`account-type${form.accountType === t.key ? ' account-type-active' : ''}`}>
                  <input
                    type="radio"
                    name="accountType"
                    value={t.key}
                    checked={form.accountType === t.key}
                    onChange={handleChange}
                  />
                  <span className="account-type-icon"><Icon name={t.icon} size={20} strokeWidth={2} /></span>
                  <strong>{t.title}</strong>
                  <small>{t.text}</small>
                </label>
              ))}
            </div>
          </div>

          <div className="auth-row">
            <label className="auth-field">
              <span>Imię</span>
              <input name="firstName" value={form.firstName} onChange={handleChange} placeholder="Jan" autoComplete="given-name" required />
            </label>
            <label className="auth-field">
              <span>Nazwisko</span>
              <input name="lastName" value={form.lastName} onChange={handleChange} placeholder="Kowalski" autoComplete="family-name" required />
            </label>
          </div>
          <label className="auth-field">
            <span>E-mail</span>
            <input type="email" name="email" value={form.email} onChange={handleChange} placeholder="jan@example.com" autoComplete="email" required />
          </label>
          <label className="auth-field">
            <span>Hasło</span>
            <input type="password" name="password" value={form.password} onChange={handleChange} placeholder="••••••••" autoComplete="new-password" required />
            <ul className="password-rules" aria-label="Wymagania hasła">
              {PASSWORD_RULES.map((r) => (
                <li key={r.label} className={r.test(form.password) ? 'ok' : ''}>
                  <Icon name="check" size={12} strokeWidth={3} /> {r.label}
                </li>
              ))}
            </ul>
          </label>

          <button type="submit" className="btn btn-primary auth-submit" disabled={loading}>
            {loading ? 'Tworzenie konta…' : 'Załóż konto'}
          </button>
          <p className="auth-small">
            Zakładając konto, akceptujesz <Link to="/regulamin">Regulamin</Link>.
          </p>
        </form>

        <p className="auth-footer-v2">
          Masz już konto? <Link to="/login">Zaloguj się</Link>
        </p>
      </div>
    </div>
  );
}
