import { useEffect, useState } from 'react';
import { Link } from 'react-router-dom';
import { useAuth } from '../hooks/useAuth';
import { useAvatar, useProfileExtras, useUserReviews } from '../hooks/useLocalData';
import { userService } from '../services/userService';
import { authService } from '../services/authService';
import { reservationService, RESERVATION_STATUS } from '../services/reservationService';
import { parkingSpotService } from '../services/parkingSpotService';
import { avatarService } from '../services/avatarService';
import { profileExtrasService } from '../services/profileExtrasService';
import { LocalStorageFullError } from '../services/localStore';
import { summarize } from '../services/reviewService';
import { getApiError } from '../utils/apiError';
import { compressSquare } from '../utils/image';
import { plural } from '../utils/plural';
import Avatar from './Avatar';
import ReviewList from './ReviewList';
import { StarRating } from './Stars';
import Icon from './Icon';
import '../styles/profile.css';

// Profile page laid out like the Stitch "profil" design, in SpotPark colours.
// Names are saved through the API; phone, owner description and photo only in this browser
// (no API for them yet); password change calls an endpoint the backend still has to add.
const MAX_PHOTO_MB = 5;
const BIO_MAX = 400;
const PASSWORD_RULES = [
  (p) => p.length >= 8,
  (p) => /\d/.test(p),
  (p) => /\p{Ll}/u.test(p),
  (p) => /\p{Lu}/u.test(p),
];

export default function ProfileSettings() {
  const { user, isOwner } = useAuth();
  const [profile, setProfile] = useState(null);
  const [loadErrors, setLoadErrors] = useState([]);
  const [stats, setStats] = useState({ rentals: null, spots: null });

  useEffect(() => {
    userService.getProfile()
      .then(setProfile)
      .catch((err) => setLoadErrors(getApiError(err, 'Nie udało się pobrać profilu.').messages));
    reservationService.getMy()
      .then((list) => setStats((s) => ({
        ...s,
        rentals: list.filter((r) => r.status === RESERVATION_STATUS.Confirmed || r.status === RESERVATION_STATUS.Completed).length,
      })))
      .catch(() => {});
    if (isOwner) {
      parkingSpotService.getMy().then((list) => setStats((s) => ({ ...s, spots: list.length }))).catch(() => {});
    }
  }, [isOwner]);

  if (!profile) {
    return loadErrors.length
      ? <div className="alert alert-error">{loadErrors.join(' ')}</div>
      : <div className="spinner-wrapper"><div className="spinner" /></div>;
  }

  return (
    <div className="pf">
      <aside className="pf-side">
        <PhotoCard profile={profile} isOwner={isOwner} />
        <RatingCard userId={user?.id ?? profile.id} verified={profile.emailConfirmed} stats={stats} isOwner={isOwner} />
      </aside>

      <div className="pf-main">
        <BasicDataCard profile={profile} onSaved={setProfile} isOwner={isOwner} />
        <PasswordCard />
        <ReviewsCard userId={user?.id ?? profile.id} />
      </div>
    </div>
  );
}

/* ---------------- left column ---------------- */

function PhotoCard({ profile, isOwner }) {
  const photo = useAvatar(profile.id);
  const [error, setError] = useState('');
  const [busy, setBusy] = useState(false);
  const name = `${profile.firstName} ${profile.lastName}`.trim();

  const pick = async (file) => {
    setError('');
    if (!file) return;
    if (!/^image\/(jpeg|png|webp)$/.test(file.type)) { setError('Wybierz plik JPG, PNG lub WebP.'); return; }
    if (file.size > MAX_PHOTO_MB * 1024 * 1024) { setError(`Zdjęcie jest za duże (maks. ${MAX_PHOTO_MB} MB).`); return; }
    setBusy(true);
    try {
      avatarService.set(profile.id, await compressSquare(file));
    } catch (err) {
      setError(err instanceof LocalStorageFullError ? 'Pamięć przeglądarki jest pełna.' : 'Nie udało się wczytać zdjęcia.');
    } finally {
      setBusy(false);
    }
  };

  const fileInput = <input type="file" accept="image/jpeg,image/png,image/webp" hidden onChange={(e) => { pick(e.target.files?.[0]); e.target.value = ''; }} />;

  return (
    <section className="pf-card pf-photo">
      <label className="pf-photo-ring" title="Zmień zdjęcie profilowe">
        <Avatar userId={profile.id} name={name} size={112} />
        <span className="pf-photo-badge"><Icon name="camera" size={16} /></span>
        {fileInput}
      </label>
      <h2>{name || 'Twój profil'}</h2>
      <p className="pf-email">{profile.email}</p>
      <div className="pf-roles">
        {(profile.roles ?? []).map((r) => (
          <span key={r}>{r === 'Owner' ? 'Właściciel' : r === 'Driver' ? 'Kierowca' : r}</span>
        ))}
        <span>od {new Date(profile.createdAt).toLocaleDateString('pl-PL', { day: 'numeric', month: 'long', year: 'numeric' })}</span>
      </div>
      <div className="pf-photo-actions">
        <label className="pf-btn pf-btn-soft">
          <Icon name="upload" size={16} /> {busy ? 'Wczytywanie…' : 'Ustaw zdjęcie'}
          {fileInput}
        </label>
        <button type="button" className="pf-btn pf-btn-outline" disabled={!photo} onClick={() => avatarService.remove(profile.id)}>Usuń</button>
      </div>
      {error ? <p className="pf-error">{error}</p> : <p className="pf-hint">JPG, PNG lub WebP, maks. {MAX_PHOTO_MB} MB · zapis w tej przeglądarce</p>}
      {!isOwner && (
        <Link to="/zostan-wlascicielem" className="pf-owner-cta">
          <Icon name="parking" size={16} /> Zostań właścicielem i udostępnij miejsce
        </Link>
      )}
    </section>
  );
}

function RatingCard({ userId, verified, stats, isOwner }) {
  const received = useUserReviews(userId);
  const all = [...received.host.list, ...received.driver.list].sort((a, b) => b.createdAt.localeCompare(a.createdAt));
  const { average, count } = summarize(all);
  const latest = all[0];

  return (
    <section className="pf-card pf-rating">
      <div className="pf-card-head-row">
        <h3>Ocena konta</h3>
        {verified && <span className="pf-badge">Zweryfikowane</span>}
      </div>

      <div className="pf-score">
        <div>
          <StarRating value={average ?? 0} size={20} />
          <small>{count ? `Na podstawie ${count} ${plural(count, ['opinii', 'opinii', 'opinii'])}` : 'Nie masz jeszcze opinii'}</small>
        </div>
        <strong>{count ? average.toFixed(1).replace('.', ',') : '–'}</strong>
      </div>

      <div className="pf-mini">
        <div>
          <strong>{stats.rentals ?? '–'}</strong>
          <span>{plural(stats.rentals ?? 0, ['Rezerwacja', 'Rezerwacje', 'Rezerwacji'])}</span>
        </div>
        <div>
          <strong>{isOwner ? stats.spots ?? '–' : received.host.count + received.driver.count}</strong>
          <span>{isOwner ? plural(stats.spots ?? 0, ['Stanowisko', 'Stanowiska', 'Stanowisk']) : 'Opinii o Tobie'}</span>
        </div>
      </div>

      <div className="pf-latest">
        <div className="pf-latest-head">
          <span>Ostatnia opinia</span>
          {latest && <em>{latest.rating.toFixed(1).replace('.', ',')} ★</em>}
        </div>
        <p>{latest ? <>„{latest.comment || 'Bez komentarza'}” — {latest.authorName}</> : 'Opinie pojawią się po pierwszych rezerwacjach.'}</p>
      </div>
    </section>
  );
}

/* ---------------- right column ---------------- */

function BasicDataCard({ profile, onSaved, isOwner }) {
  const extras = useProfileExtras(profile.id);
  const [form, setForm] = useState(() => ({
    firstName: profile.firstName,
    lastName: profile.lastName,
    phone: extras?.phone ?? '',
    bio: extras?.bio ?? '',
  }));
  const [saving, setSaving] = useState(false);
  const [message, setMessage] = useState('');
  const [errors, setErrors] = useState([]);
  const set = (field) => (e) => setForm((f) => ({ ...f, [field]: e.target.value }));

  const save = async (e) => {
    e.preventDefault();
    setMessage('');
    const problems = [];
    if (!form.firstName.trim()) problems.push('Podaj imię.');
    if (!form.lastName.trim()) problems.push('Podaj nazwisko.');
    if (form.phone.trim() && !/^\+?[\d\s-]{9,16}$/.test(form.phone.trim())) problems.push('Podaj poprawny numer telefonu, np. +48 600 100 200.');
    setErrors(problems);
    if (problems.length) return;

    setSaving(true);
    try {
      const updated = await userService.updateProfile({ firstName: form.firstName.trim(), lastName: form.lastName.trim() });
      profileExtrasService.set(profile.id, { phone: form.phone.trim(), bio: form.bio.trim() });
      onSaved(updated);
      setMessage('Zapisano dane profilu.');
    } catch (err) {
      setErrors(err instanceof LocalStorageFullError
        ? ['Pamięć przeglądarki jest pełna.']
        : getApiError(err, 'Nie udało się zapisać profilu.').messages);
    } finally {
      setSaving(false);
    }
  };

  return (
    <section className="pf-card">
      <div className="pf-card-head">
        <h2>Dane podstawowe</h2>
        <p>Zaktualizuj swoje imię, nazwisko i dane kontaktowe{isOwner ? ' oraz opis widoczny dla kierowców' : ''}.</p>
      </div>
      <form className="pf-form" onSubmit={save} noValidate>
        <div className="pf-grid">
          <label className="pf-field"><span>Imię</span>
            <input value={form.firstName} onChange={set('firstName')} autoComplete="given-name" />
          </label>
          <label className="pf-field"><span>Nazwisko</span>
            <input value={form.lastName} onChange={set('lastName')} autoComplete="family-name" />
          </label>
          <label className="pf-field"><span>Adres e-mail</span>
            <span className="pf-icon-input">
              <Icon name="mail" size={18} />
              <input value={profile.email} readOnly title="Zmiana adresu e-mail nie jest jeszcze dostępna" />
            </span>
          </label>
          <label className="pf-field"><span>Numer telefonu</span>
            <span className="pf-icon-input">
              <Icon name="phone" size={18} />
              <input className="pf-mono" value={form.phone} onChange={set('phone')} placeholder="+48 600 100 200" autoComplete="tel" inputMode="tel" />
            </span>
          </label>
        </div>
        {isOwner && (
          <label className="pf-field"><span>Opis właściciela (widoczny przy stanowiskach)</span>
            <textarea
              rows={3}
              maxLength={BIO_MAX}
              value={form.bio}
              onChange={set('bio')}
              placeholder="Np. gdzie są Twoje miejsca, jak wygląda wjazd i jak najszybciej się z Tobą skontaktować."
            />
          </label>
        )}
        {errors.length > 0 && <div className="alert alert-error">{errors.join(' ')}</div>}
        {message && <div className="alert alert-success">{message}</div>}
        <div className="pf-actions">
          <span className="pf-hint">E-mail zmienia się na razie tylko przez administratora. Telefon i opis są zapisywane w tej przeglądarce.</span>
          <button type="submit" className="pf-btn pf-btn-primary" disabled={saving}>{saving ? 'Zapisywanie…' : 'Zapisz dane profilu'}</button>
        </div>
      </form>
    </section>
  );
}

function PasswordInput({ value, onChange, placeholder, autoComplete }) {
  const [visible, setVisible] = useState(false);
  return (
    <span className="pf-password">
      <input type={visible ? 'text' : 'password'} value={value} onChange={onChange} placeholder={placeholder} autoComplete={autoComplete} />
      <button type="button" onClick={() => setVisible((v) => !v)} aria-label={visible ? 'Ukryj hasło' : 'Pokaż hasło'}>
        <Icon name={visible ? 'eyeOff' : 'eye'} size={18} />
      </button>
    </span>
  );
}

function PasswordCard() {
  const [form, setForm] = useState({ current: '', next: '', repeat: '' });
  const [saving, setSaving] = useState(false);
  const [message, setMessage] = useState('');
  const [errors, setErrors] = useState([]);
  const set = (field) => (e) => setForm((f) => ({ ...f, [field]: e.target.value }));

  const submit = async (e) => {
    e.preventDefault();
    setMessage('');
    const problems = [];
    if (!form.current) problems.push('Podaj obecne hasło.');
    if (!PASSWORD_RULES.every((rule) => rule(form.next))) problems.push('Nowe hasło musi mieć min. 8 znaków, cyfrę, małą i wielką literę.');
    if (form.next !== form.repeat) problems.push('Powtórzone hasło jest inne niż nowe hasło.');
    setErrors(problems);
    if (problems.length) return;

    setSaving(true);
    try {
      await authService.changePassword(form.current, form.next);
      setForm({ current: '', next: '', repeat: '' });
      setMessage('Hasło zostało zmienione.');
    } catch (err) {
      const { status, messages } = getApiError(err, 'Nie udało się zmienić hasła.');
      setErrors(status === 404 || status === 405
        ? ['Zmiana hasła nie jest jeszcze dostępna w API — funkcja zadziała, gdy backend ją udostępni.']
        : messages);
    } finally {
      setSaving(false);
    }
  };

  return (
    <section className="pf-card">
      <div className="pf-card-head">
        <h2>Hasło i bezpieczeństwo</h2>
        <p>Ustaw silne hasło: co najmniej 8 znaków, cyfra, mała i wielka litera.</p>
      </div>
      <form className="pf-form" onSubmit={submit} noValidate>
        <div className="pf-grid pf-grid-3">
          <label className="pf-field"><span>Obecne hasło</span>
            <PasswordInput value={form.current} onChange={set('current')} placeholder="••••••••" autoComplete="current-password" />
          </label>
          <label className="pf-field"><span>Nowe hasło</span>
            <PasswordInput value={form.next} onChange={set('next')} placeholder="Min. 8 znaków" autoComplete="new-password" />
          </label>
          <label className="pf-field"><span>Powtórz nowe hasło</span>
            <PasswordInput value={form.repeat} onChange={set('repeat')} placeholder="Powtórz hasło" autoComplete="new-password" />
          </label>
        </div>
        {errors.length > 0 && <div className="alert alert-error">{errors.join(' ')}</div>}
        {message && <div className="alert alert-success">{message}</div>}
        <div className="pf-actions pf-actions-end">
          <button type="submit" className="pf-btn pf-btn-navy" disabled={saving}>{saving ? 'Zmienianie…' : 'Zmień hasło'}</button>
        </div>
      </form>
    </section>
  );
}

function ReviewsCard({ userId }) {
  const received = useUserReviews(userId);
  const all = [...received.host.list, ...received.driver.list].sort((a, b) => b.createdAt.localeCompare(a.createdAt));
  return (
    <section className="pf-card">
      <div className="pf-card-head pf-card-head-row">
        <div>
          <h2>Opinie o Tobie</h2>
          <p>Oceny od kierowców (jako gospodarz) i od gospodarzy (jako kierowca).</p>
        </div>
        <div className="pf-split">
          <span>Gospodarz <strong>{received.host.count ? received.host.average.toFixed(1).replace('.', ',') : '–'}</strong></span>
          <span>Kierowca <strong>{received.driver.count ? received.driver.average.toFixed(1).replace('.', ',') : '–'}</strong></span>
        </div>
      </div>
      <ReviewList reviews={all} limit={5} emptyText="Nie masz jeszcze opinii. Pojawią się po pierwszych rezerwacjach." />
    </section>
  );
}
