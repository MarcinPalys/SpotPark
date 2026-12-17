import { useState } from 'react';
import { Link, useLocation, useNavigate, useSearchParams } from 'react-router-dom';
import { useAuth } from '../hooks/useAuth';
import { authService } from '../services/authService';
import { getApiError } from '../utils/apiError';
import Icon from '../components/Icon';
import '../styles/auth.css';

export default function LoginPage() {
  const { login } = useAuth();
  const navigate = useNavigate();
  // Where to go back after logging in (e.g. the booking page that sent us here).
  const from = useLocation().state?.from;
  const redirectTo = typeof from === 'string' && from.startsWith('/') ? from : '/';
  // The link from the confirmation e-mail ends here: /login?emailConfirmed=true|false
  const [searchParams] = useSearchParams();
  const emailConfirmed = searchParams.get('emailConfirmed');

  const [form, setForm] = useState({ email: '', password: '' });
  const [errors, setErrors] = useState([]);
  const [needsConfirmation, setNeedsConfirmation] = useState(emailConfirmed === 'false');
  const [resendMessage, setResendMessage] = useState('');
  const [loading, setLoading] = useState(false);
  const [resending, setResending] = useState(false);

  const handleChange = (e) => setForm({ ...form, [e.target.name]: e.target.value });

  const handleSubmit = async (e) => {
    e.preventDefault();
    setErrors([]);
    setResendMessage('');
    setLoading(true);
    try {
      await login(form.email.trim(), form.password);
      navigate(redirectTo, { replace: true });
    } catch (err) {
      const { status, messages, data } = getApiError(err);
      if (status === 403 && data?.requiresEmailConfirmation) {
        setNeedsConfirmation(true);
        setErrors([data.message || 'Najpierw potwierdź adres e-mail — kliknij link, który wysłaliśmy.']);
      } else {
        setNeedsConfirmation(false);
        setErrors(status === 401 ? [data?.message || 'Nieprawidłowy e-mail lub hasło.'] : messages);
      }
    } finally {
      setLoading(false);
    }
  };

  const resend = async () => {
    if (!form.email.trim()) {
      setErrors(['Wpisz adres e-mail, na który mamy wysłać link.']);
      return;
    }
    setResending(true);
    try {
      const data = await authService.resendConfirmation(form.email.trim());
      setErrors([]);
      setResendMessage(data.message || 'Jeśli konto istnieje i nie jest jeszcze aktywne, wysłaliśmy nowy link.');
    } catch (err) {
      setErrors(getApiError(err).messages);
    } finally {
      setResending(false);
    }
  };

  return (
    <div className="auth-screen">
      <div className="auth-box">
        <img src="/favicon.png" alt="" className="auth-logo" width="56" height="56" />
        <h1>Zaloguj się</h1>
        <p className="auth-lead">Witaj ponownie w SpotPark.</p>

        {emailConfirmed === 'true' && (
          <div className="auth-alert auth-alert-success">
            <Icon name="check" size={18} strokeWidth={2.4} />
            <span>Konto jest aktywne — możesz się zalogować.</span>
          </div>
        )}
        {emailConfirmed === 'false' && !resendMessage && (
          <div className="auth-alert auth-alert-error">
            <Icon name="info" size={18} />
            <span>Link aktywacyjny jest nieprawidłowy albo wygasł. Wpisz e-mail i wyślij nowy link.</span>
          </div>
        )}
        {errors.length > 0 && (
          <div className="auth-alert auth-alert-error" role="alert">
            <Icon name="info" size={18} />
            <ul>{errors.map((m) => <li key={m}>{m}</li>)}</ul>
          </div>
        )}
        {resendMessage && (
          <div className="auth-alert auth-alert-success">
            <Icon name="check" size={18} strokeWidth={2.4} />
            <span>{resendMessage}</span>
          </div>
        )}

        <form onSubmit={handleSubmit} className="auth-form-v2">
          <label className="auth-field">
            <span>E-mail</span>
            <input type="email" name="email" value={form.email} onChange={handleChange} placeholder="jan@example.com" autoComplete="email" required />
          </label>
          <label className="auth-field">
            <span>Hasło</span>
            <input type="password" name="password" value={form.password} onChange={handleChange} placeholder="••••••••" autoComplete="current-password" required />
          </label>
          <button type="submit" className="btn btn-primary auth-submit" disabled={loading}>
            {loading ? 'Logowanie…' : 'Zaloguj się'}
          </button>
        </form>

        {needsConfirmation && (
          <button type="button" className="btn btn-outline auth-secondary" onClick={resend} disabled={resending}>
            <Icon name="upload" size={16} /> {resending ? 'Wysyłanie…' : 'Wyślij link ponownie'}
          </button>
        )}

        <p className="auth-footer-v2">
          Nie masz konta? <Link to="/register">Załóż konto</Link>
        </p>
      </div>
    </div>
  );
}
