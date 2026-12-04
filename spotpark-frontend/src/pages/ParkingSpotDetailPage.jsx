import { useEffect, useState } from 'react';
import { Link, useLocation, useNavigate, useParams, useSearchParams } from 'react-router-dom';
import { parkingSpotService } from '../services/parkingSpotService';
import { reservationService } from '../services/reservationService';
import { useAuth } from '../context/AuthContext';
import Icon from '../components/Icon';
import SpotLocationMap from '../components/map/SpotLocationMap';
import { distanceKm, formatDistance, hasCoordinates } from '../utils/geo';
import {
  defaultTimeWindow, hoursBetween, isInPast, isTime, minutesToTime, timeToMinutes, toDateInput,
} from '../utils/time';
import { plural } from '../utils/plural';
import { SPOT_FILTERS, matchesFilter, spotAmenities } from '../utils/spotCategories';
import '../styles/spot-detail.css';

const RYNEK = { lat: 50.0617, lng: 19.9373 };
const WALK_METERS_PER_MIN = 80;
const MIN_HOURS = 0.5; // regulamin § 5: minimum 30 minutes
const PLATE_KEY = 'spotpark.plate';

const PAYMENT_METHODS = [
  { key: 'blik', label: 'BLIK' },
  { key: 'card', label: 'Karta' },
  { key: 'transfer', label: 'Przelew' },
];

const AMENITY_ICONS = [
  { pattern: /gara[żz]|zadasz/i, icon: 'car', title: 'Rodzaj miejsca' },
  { pattern: /bram|szlaban|kod|pilot/i, icon: 'parking', title: 'Dostęp do bramy' },
  { pattern: /monitor|ochron/i, icon: 'shield', title: 'Bezpieczeństwo' },
  { pattern: /ev|[łl]adowark/i, icon: 'bolt', title: 'Ładowanie' },
  { pattern: /24\/7/i, icon: 'clock', title: 'Dostępność' },
];

const formatMoney = (value) =>
  `${value.toLocaleString('pl-PL', { minimumFractionDigits: 2, maximumFractionDigits: 2 })} zł`;

const isDateTime = (v) => /^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}$/.test(v ?? '');

function readStoredPlate() {
  try {
    return localStorage.getItem(PLATE_KEY) ?? '';
  } catch {
    return '';
  }
}

export default function ParkingSpotDetailPage() {
  const { id } = useParams();
  const { isAuthenticated } = useAuth();
  const navigate = useNavigate();
  const location = useLocation();
  const justCreated = location.state?.justCreated;
  const [searchParams] = useSearchParams();

  const [spot, setSpot] = useState(null);
  const [loading, setLoading] = useState(true);
  const [loadError, setLoadError] = useState('');

  // The home-page search passes ?start=YYYY-MM-DDTHH:mm&end=… to pre-fill the form.
  const [form, setForm] = useState(() => {
    const qStart = searchParams.get('start');
    const qEnd = searchParams.get('end');
    if (isDateTime(qStart) && isDateTime(qEnd) && qStart.slice(0, 10) === qEnd.slice(0, 10)) {
      return { date: qStart.slice(0, 10), start: qStart.slice(11), end: qEnd.slice(11) };
    }
    return { date: toDateInput(), ...defaultTimeWindow() };
  });
  const [plate, setPlate] = useState(readStoredPlate);
  const [payment, setPayment] = useState('blik');
  const [submitted, setSubmitted] = useState(false);
  const [saving, setSaving] = useState(false);
  const [saveError, setSaveError] = useState('');
  const [reservation, setReservation] = useState(null);

  useEffect(() => {
    parkingSpotService.getById(id)
      .then(setSpot)
      .catch(() => setLoadError('Nie znaleziono tego miejsca parkingowego.'))
      .finally(() => setLoading(false));
  }, [id]);

  if (loading) {
    return <div className="container page"><div className="spinner-wrapper"><div className="spinner" /></div></div>;
  }
  if (loadError) {
    return (
      <div className="container page">
        <div className="alert alert-error">{loadError}</div>
        <Link to="/" className="btn btn-outline">Wróć do mapy</Link>
      </div>
    );
  }

  // ----- derived -----
  const price = Number(spot.pricePerHour);
  const amenities = spotAmenities(spot);
  const description = (spot.description ?? '').replace(/\n*Udogodnienia:.*$/m, '').trim();
  const category = SPOT_FILTERS.find((f) => f.pattern && matchesFilter(spot, f.key))?.type;
  const photo = spot.imageUrls?.[0];
  const mapped = hasCoordinates(spot);
  const fromRynek = mapped ? distanceKm(RYNEK, { lat: spot.latitude, lng: spot.longitude }) : null;
  const walkMinutes = fromRynek != null ? Math.max(1, Math.round((fromRynek * 1000) / WALK_METERS_PER_MIN)) : null;

  const timesValid = isTime(form.start) && isTime(form.end) && timeToMinutes(form.end) > timeToMinutes(form.start);
  const hours = timesValid ? hoursBetween(form.start, form.end) : 0;
  const total = hours * price;
  const startDate = new Date(`${form.date}T${form.start}`);
  const plateValue = plate.trim().toUpperCase().replace(/\s+/g, ' ');

  const errors = {};
  if (!timesValid) errors.time = 'Godzina wyjazdu musi być późniejsza niż godzina wjazdu.';
  else if (hours < MIN_HOURS) errors.time = 'Minimalny czas rezerwacji to 30 minut.';
  else if (isInPast(form.date, form.start)) errors.time = 'Godzina wjazdu już minęła — wybierz późniejszy termin.';
  if (!/^[A-Z0-9 ]{4,10}$/.test(plateValue)) errors.plate = 'Podaj numer rejestracyjny, np. KR 12345.';
  const showError = (field) => submitted && errors[field];

  const tiles = amenities.length
    ? amenities.slice(0, 6).map((name) => {
      const match = AMENITY_ICONS.find((a) => a.pattern.test(name));
      return { icon: match?.icon ?? 'check', title: match?.title ?? 'Udogodnienie', text: name };
    })
    : [
      { icon: 'parking', title: 'Miejsce prywatne', text: category ?? 'Udostępnione przez gospodarza' },
      { icon: 'calendar', title: 'Rezerwacja', text: 'Na wybrane godziny, od zaraz' },
      { icon: 'shield', title: 'Zasady', text: '10 minut tolerancji po czasie' },
    ];

  // ----- handlers -----
  const normalizeTimes = () => {
    setForm((f) => {
      const fallback = defaultTimeWindow();
      const start = isTime(f.start) ? f.start : fallback.start;
      let end = isTime(f.end) ? f.end : fallback.end;
      if (timeToMinutes(end) <= timeToMinutes(start)) {
        end = minutesToTime(Math.min(timeToMinutes(start) + 120, 23 * 60 + 59));
      }
      return { ...f, start, end };
    });
  };

  const handleSubmit = async (e) => {
    e.preventDefault();
    setSubmitted(true);
    setSaveError('');
    if (!isAuthenticated) {
      navigate('/login', { state: { from: `${location.pathname}${location.search}` } });
      return;
    }
    if (Object.keys(errors).length) return;

    try {
      localStorage.setItem(PLATE_KEY, plateValue);
    } catch {
      // ignore — only a convenience
    }

    setSaving(true);
    try {
      // The API currently accepts only the spot and the time range
      // (no licence plate / payment method yet — Przelewy24 is a later phase).
      const res = await reservationService.create({
        parkingSpotId: spot.id,
        startDate: startDate.toISOString(),
        endDate: new Date(`${form.date}T${form.end}`).toISOString(),
      });
      setReservation(res);
    } catch (err) {
      const status = err.response?.status;
      setSaveError(
        status === 401 ? 'Sesja wygasła. Zaloguj się ponownie, aby zarezerwować.'
          : status === 400 || status === 409 ? (err.response?.data?.error || 'To miejsce jest już zajęte w wybranym terminie.')
            : 'Nie udało się utworzyć rezerwacji. Sprawdź, czy serwer działa, i spróbuj ponownie.',
      );
    } finally {
      setSaving(false);
    }
  };

  const canReserve = spot.isAvailable && !spot.isLocal;

  return (
    <div className="spot-page">
      {/* Contextual sub-header */}
      <div className="spot-subheader">
        <div className="spot-subheader-inner">
          <div className="spot-subheader-left">
            <Link to="/" className="spot-back"><Icon name="arrowRight" size={18} className="flip" /> Wróć do mapy</Link>
            <span className="spot-subheader-divider" aria-hidden="true" />
            <span className="spot-subheader-title">Szczegóły stanowiska i rezerwacja</span>
          </div>
          <span className="soft-badge">Natychmiastowe potwierdzenie</span>
        </div>
      </div>

      <div className="spot-main">
        {justCreated && (
          <div className="alert alert-success spot-created">
            <strong>Miejsce zostało wystawione.</strong>{' '}
            {spot.isLocal
              ? 'Zapisaliśmy je w tej przeglądarce. Widać je już na mapie na stronie głównej.'
              : 'Kierowcy zobaczą je teraz na mapie.'}
          </div>
        )}

        <div className="spot-grid">
          {/* LEFT: details */}
          <section className="spot-details" aria-label="Informacje o miejscu parkingowym">
            <div className="spot-media">
              {photo ? (
                <img src={photo} alt={spot.title} />
              ) : mapped ? (
                <SpotLocationMap lat={spot.latitude} lng={spot.longitude} />
              ) : (
                <div className="spot-media-empty"><Icon name="parking" size={48} strokeWidth={1.4} /></div>
              )}
            </div>
            {spot.imageUrls?.length > 1 && (
              <div className="spot-thumbs">
                {spot.imageUrls.slice(1, 3).map((url, i) => <img key={i} src={url} alt={`${spot.title} – zdjęcie ${i + 2}`} />)}
              </div>
            )}

            <div className="spot-title-row">
              <div className="spot-title-text">
                <div className="spot-badges">
                  <span className={`soft-badge${spot.isAvailable ? '' : ' soft-badge-off'}`}>
                    {spot.isAvailable ? 'Dostępne dziś' : 'Obecnie niedostępne'}
                  </span>
                  {category && <span className="spot-category">{category}</span>}
                </div>
                <h1>{spot.title}</h1>
                <p>
                  {spot.address}
                  {fromRynek != null && <> • {formatDistance(fromRynek)} od Rynku Głównego ({walkMinutes} min pieszo)</>}
                </p>
                {spot.averageRating != null && (
                  <p className="spot-rating">
                    <Icon name="star" size={16} filled /> <strong>{spot.averageRating.toFixed(1).replace('.', ',')}</strong>
                    {' '}({spot.reviewCount} {plural(spot.reviewCount, ['opinia', 'opinie', 'opinii'])})
                  </p>
                )}
              </div>
              <div className="spot-price">
                <strong>{formatMoney(price)}/h</strong>
                <span>za godzinę parkowania</span>
              </div>
            </div>

            <div className="spot-tiles">
              {tiles.map((t) => (
                <div key={t.text} className="spot-tile">
                  <Icon name={t.icon} size={22} className="spot-tile-icon" />
                  <div>
                    <p className="spot-tile-title">{t.title}</p>
                    <p className="spot-tile-text">{t.text}</p>
                  </div>
                </div>
              ))}
            </div>

            <section className="spot-box spot-box-muted">
              <h2>Zasady wjazdu i opis właściciela</h2>
              <p className="spot-description">
                {description || 'Gospodarz nie dodał jeszcze opisu. Szczegóły dojazdu otrzymasz po potwierdzeniu rezerwacji.'}
              </p>
            </section>

            {photo && mapped && (
              <section className="spot-box">
                <h2>Lokalizacja</h2>
                <div className="spot-box-map">
                  <SpotLocationMap lat={spot.latitude} lng={spot.longitude} />
                </div>
              </section>
            )}

            <section className="spot-box spot-owner">
              <div className="spot-owner-avatar" aria-hidden="true"><Icon name="user" size={24} /></div>
              <div>
                <div className="spot-owner-name">
                  <h3>Gospodarz SpotPark</h3>
                  <span className="soft-badge">Prywatny właściciel</span>
                </div>
                <p>
                  {spot.reviewCount > 0
                    ? `${spot.reviewCount} ${plural(spot.reviewCount, ['opinia', 'opinie', 'opinii'])} kierowców o tym miejscu`
                    : 'Nowe miejsce — bądź pierwszym kierowcą, który je oceni'}
                </p>
              </div>
            </section>
          </section>

          {/* RIGHT: booking */}
          <aside className="booking" aria-label="Formularz rezerwacji">
            <div className="booking-head">
              <h2>Zarezerwuj termin</h2>
              <span>{formatMoney(price)}/h</span>
            </div>

            {reservation ? (
              <div className="booking-success">
                <Icon name="check" size={22} strokeWidth={2.4} />
                <div>
                  <strong>Rezerwacja potwierdzona!</strong>
                  <p>
                    {form.date.split('-').reverse().join('.')}, {form.start}–{form.end} · {formatMoney(Number(reservation.totalCost ?? total))}.
                    Szczegóły znajdziesz w <Link to="/dashboard">panelu</Link>.
                  </p>
                </div>
              </div>
            ) : (
              <form className="booking-form" onSubmit={handleSubmit} noValidate>
                <label className="booking-field">
                  <span>Data parkowania</span>
                  <input
                    type="date"
                    value={form.date}
                    min={toDateInput()}
                    onChange={(e) => e.target.value && setForm((f) => ({ ...f, date: e.target.value }))}
                  />
                </label>

                <div className="booking-row">
                  <label className="booking-field">
                    <span>Godzina wjazdu</span>
                    <input
                      type="time"
                      value={form.start}
                      onChange={(e) => setForm((f) => ({ ...f, start: e.target.value }))}
                      onBlur={normalizeTimes}
                    />
                  </label>
                  <label className="booking-field">
                    <span>Godzina wyjazdu</span>
                    <input
                      type="time"
                      value={form.end}
                      onChange={(e) => setForm((f) => ({ ...f, end: e.target.value }))}
                      onBlur={normalizeTimes}
                    />
                  </label>
                </div>
                {showError('time') && <p className="field-error">{errors.time}</p>}

                <label className="booking-field">
                  <span>Numer rejestracyjny pojazdu</span>
                  <input
                    type="text"
                    className="plate-input"
                    value={plate}
                    onChange={(e) => setPlate(e.target.value.toUpperCase())}
                    placeholder="np. KR 12345"
                    maxLength={10}
                    aria-invalid={Boolean(showError('plate'))}
                  />
                  <small>Potrzebny do weryfikacji wjazdu przez właściciela</small>
                </label>
                {showError('plate') && <p className="field-error">{errors.plate}</p>}

                <fieldset className="booking-payment">
                  <legend>Metoda płatności</legend>
                  <div className="payment-options">
                    {PAYMENT_METHODS.map((m) => (
                      <label key={m.key} className={`payment-option${payment === m.key ? ' payment-option-active' : ''}`}>
                        <input
                          type="radio"
                          name="payment"
                          value={m.key}
                          checked={payment === m.key}
                          onChange={() => setPayment(m.key)}
                        />
                        {m.label}
                      </label>
                    ))}
                  </div>
                </fieldset>

                <div className="price-breakdown">
                  <div>
                    <span>{hours > 0 ? `${hours.toLocaleString('pl-PL')} godz. × ${formatMoney(price)}` : 'Wybierz godziny'}</span>
                    <span>{formatMoney(total)}</span>
                  </div>
                  <div>
                    <span>Opłata serwisowa SpotPark</span>
                    <span>0,00 zł</span>
                  </div>
                  <hr />
                  <div className="price-total">
                    <span>Łącznie do zapłaty</span>
                    <strong>{formatMoney(total)}</strong>
                  </div>
                </div>

                {saveError && <div className="alert alert-error">{saveError}</div>}
                {!canReserve && (
                  <p className="booking-note">
                    {spot.isLocal
                      ? 'To ogłoszenie jest zapisane tylko w tej przeglądarce, więc nie można go jeszcze zarezerwować.'
                      : 'To miejsce jest obecnie niedostępne.'}
                  </p>
                )}

                <button type="submit" className="btn btn-primary booking-submit" disabled={saving || !canReserve}>
                  <Icon name="shield" size={20} />
                  {saving
                    ? 'Rezerwowanie…'
                    : isAuthenticated
                      ? `Zarezerwuj i zapłać ${formatMoney(total)}`
                      : 'Zaloguj się, aby zarezerwować'}
                </button>
                <p className="booking-footnote">
                  Rezerwując, akceptujesz <Link to="/regulamin">Regulamin</Link> (m.in. 10 min tolerancji i kary za niezwolnienie miejsca).
                </p>
              </form>
            )}
          </aside>
        </div>
      </div>
    </div>
  );
}
