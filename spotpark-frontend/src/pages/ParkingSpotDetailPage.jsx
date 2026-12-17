import { useEffect, useState } from 'react';
import { Link, useLocation, useNavigate, useParams, useSearchParams } from 'react-router-dom';
import { parkingSpotService } from '../services/parkingSpotService';
import { reservationService } from '../services/reservationService';
import { paymentService } from '../services/paymentService';
import { availabilityService } from '../services/availabilityService';
import { useAuth } from '../hooks/useAuth';
import Icon from '../components/Icon';
import SpotLocationMap from '../components/map/SpotLocationMap';
import Avatar from '../components/Avatar';
import ReviewList from '../components/ReviewList';
import { StarRating } from '../components/Stars';
import { useProfileExtras, useSpotReviews, useUserReviews } from '../hooks/useLocalData';
import { distanceKm, formatDistance, hasCoordinates } from '../utils/geo';
import { getApiError } from '../utils/apiError';
import {
  defaultTimeWindow, formatDateTime, formatTime, hoursBetween, isInPast, isTime, minutesToTime,
  timeToMinutes, toDateInput, toLocalParts, toUtcIso,
} from '../utils/time';
import { plural } from '../utils/plural';
import { SPOT_FILTERS, matchesFilter, spotAmenities } from '../utils/spotCategories';
import '../styles/spot-detail.css';

const RYNEK = { lat: 50.0617, lng: 19.9373 };
const WALK_METERS_PER_MIN = 80;
const MIN_HOURS = 0.5; // regulamin § 5: minimum 30 minutes
const PLATE_KEY = 'spotpark.plate';
const FREE_SLOTS_DAYS = 14;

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

/** "pt, 19 gru · 08:00–18:00" (same day) or "19 gru, 08:00 → 21 gru, 18:00". */
function formatSlot(slot) {
  const start = new Date(slot.startDate);
  const end = new Date(slot.endDate);
  const sameDay = toDateInput(start) === toDateInput(end)
    || (end.getTime() - start.getTime() <= 24 * 3600 * 1000 && end.getHours() === 0 && end.getMinutes() === 0);
  if (sameDay) {
    const day = start.toLocaleDateString('pl-PL', { weekday: 'short', day: 'numeric', month: 'short' });
    return `${day} · ${formatTime(slot.startDate)}–${formatTime(slot.endDate)}`;
  }
  return `${formatDateTime(slot.startDate)} → ${formatDateTime(slot.endDate)}`;
}

/** Form values for a free slot: its first day, from the slot start (or now) for up to 2 hours. */
function slotToForm(slot) {
  const now = new Date();
  const slotStart = new Date(slot.startDate);
  const start = slotStart > now ? slotStart : new Date(Math.ceil(now.getTime() / (15 * 60000)) * 15 * 60000);
  const { date, time } = toLocalParts(start);
  const dayEnd = new Date(`${date}T23:59`);
  const end = new Date(Math.min(new Date(slot.endDate).getTime(), start.getTime() + 2 * 3600000, dayEnd.getTime()));
  return { date, start: time, end: toLocalParts(end).time };
}

export default function ParkingSpotDetailPage() {
  const { id } = useParams();
  const { isAuthenticated, user } = useAuth();
  const navigate = useNavigate();
  const location = useLocation();
  const created = location.state?.justCreated ? location.state : null;
  const [searchParams] = useSearchParams();

  const [spot, setSpot] = useState(null);
  const [loading, setLoading] = useState(true);
  const [loadError, setLoadError] = useState('');
  const [slots, setSlots] = useState(null); // free slots (availability minus reservations), null = loading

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
  const [submitted, setSubmitted] = useState(false);
  const [step, setStep] = useState(null); // 'reserving' | 'paying' while the booking is in progress
  const [saveErrors, setSaveErrors] = useState([]);
  const [unpaid, setUnpaid] = useState(null); // reservation created, but the payment could not be started
  // Reviews (frontend-only for now) of the spot and of its host.
  const spotReviews = useSpotReviews(id);
  const hostReviews = useUserReviews(spot?.ownerId ?? null).host;
  const hostBio = useProfileExtras(spot?.ownerId ?? null)?.bio;

  useEffect(() => {
    parkingSpotService.getById(id)
      .then(setSpot)
      .catch(() => setLoadError('Nie znaleziono tego miejsca parkingowego.'))
      .finally(() => setLoading(false));
  }, [id]);

  useEffect(() => {
    const from = new Date();
    const to = new Date(from.getTime() + FREE_SLOTS_DAYS * 24 * 3600 * 1000);
    availabilityService.freeSlots(id, from.toISOString(), to.toISOString())
      .then(setSlots)
      .catch(() => setSlots([]));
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
  const isOwnSpot = Boolean(user?.id) && spot.ownerId === user.id;
  // Local reviews win over the API average (the API has no review endpoint yet).
  const ratingCount = spotReviews.count || spot.reviewCount || 0;
  const ratingAverage = spotReviews.count ? spotReviews.average : spot.averageRating ?? 0;

  const timesValid = isTime(form.start) && isTime(form.end) && timeToMinutes(form.end) > timeToMinutes(form.start);
  const hours = timesValid ? hoursBetween(form.start, form.end) : 0;
  const total = hours * price;
  const plateValue = plate.trim().toUpperCase().replace(/\s+/g, ' ');

  // Does the chosen period fit into one of the free slots?
  const chosenStart = timesValid ? new Date(`${form.date}T${form.start}`).getTime() : null;
  const chosenEnd = timesValid ? new Date(`${form.date}T${form.end}`).getTime() : null;
  const fitsSlot = !slots || !timesValid || slots.some((s) =>
    new Date(s.startDate).getTime() <= chosenStart && chosenEnd <= new Date(s.endDate).getTime());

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
    setSaveErrors([]);
    setUnpaid(null);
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

    // 1) reservation (status 0 = waiting for payment, 15 minutes to pay)
    setStep('reserving');
    let reservation;
    try {
      reservation = await reservationService.create({
        parkingSpotId: spot.id,
        startDate: toUtcIso(form.date, form.start),
        endDate: toUtcIso(form.date, form.end),
      });
    } catch (err) {
      setSaveErrors(getApiError(err, 'Nie udało się utworzyć rezerwacji.').messages);
      setStep(null);
      return;
    }

    // 2) payment -> 3) redirect to the gateway (locally the Mock gateway returns at once)
    setStep('paying');
    try {
      const payment = await paymentService.start(reservation.id);
      if (payment.redirectUrl) {
        window.location.href = payment.redirectUrl;
      } else {
        navigate(`/payments/return?paymentId=${payment.id}`);
      }
    } catch (err) {
      setUnpaid({ reservation, messages: getApiError(err, 'Nie udało się rozpocząć płatności.').messages });
      setStep(null);
    }
  };

  const canReserve = spot.isAvailable && !isOwnSpot;
  const busy = Boolean(step);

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
          <span className="soft-badge">Płatność online · Przelewy24</span>
        </div>
      </div>

      <div className="spot-main">
        {created && (
          <div className={`alert ${created.windowsFailed ? 'alert-warning' : 'alert-success'} spot-created`}>
            <strong>Miejsce zostało wystawione.</strong>{' '}
            Dodano {created.windowsAdded} {plural(created.windowsAdded, ['termin', 'terminy', 'terminów'])} dostępności.
            {created.windowsFailed > 0 && (
              <> Nie udało się dodać {created.windowsFailed} — uzupełnij je w <Link to="/dashboard">panelu właściciela</Link>.</>
            )}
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
                    {spot.isAvailable ? 'Aktywna oferta' : 'Oferta wstrzymana'}
                  </span>
                  {category && <span className="spot-category">{category}</span>}
                </div>
                <h1>{spot.title}</h1>
                <p>
                  {spot.address}
                  {fromRynek != null && <> • {formatDistance(fromRynek)} od Rynku Głównego ({walkMinutes} min pieszo)</>}
                </p>
                {ratingCount > 0 && (
                  <a className="spot-rating" href="#opinie">
                    <Icon name="star" size={16} filled /> <strong>{ratingAverage.toFixed(1).replace('.', ',')}</strong>
                    {' '}({ratingCount} {plural(ratingCount, ['opinia', 'opinie', 'opinii'])})
                  </a>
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

            <section className="spot-box" id="opinie">
              <div className="spot-reviews-head">
                <h2>Opinie kierowców</h2>
                {spotReviews.count > 0 && (
                  <span className="rating-chip">
                    <StarRating value={spotReviews.average} size={16} />
                    <strong>{spotReviews.average.toFixed(1).replace('.', ',')}</strong> · {spotReviews.count}{' '}
                    {plural(spotReviews.count, ['opinia', 'opinie', 'opinii'])}
                  </span>
                )}
              </div>
              <ReviewList
                reviews={spotReviews.list}
                limit={6}
                emptyText="To miejsce nie ma jeszcze opinii. Kierowcy mogą je ocenić po opłaconej rezerwacji (w panelu „Moje rezerwacje”)."
              />
            </section>

            <section className="spot-box spot-owner">
              <Avatar userId={spot.ownerId} name={isOwnSpot ? user?.firstName : 'Gospodarz'} size={52} />
              <div>
                <div className="spot-owner-name">
                  <h3>{isOwnSpot ? 'To Twoje miejsce' : 'Gospodarz SpotPark'}</h3>
                  <span className="soft-badge">Prywatny właściciel</span>
                </div>
                {hostReviews.count > 0 ? (
                  <p className="rating-chip">
                    <StarRating value={hostReviews.average} size={14} />
                    <strong>{hostReviews.average.toFixed(1).replace('.', ',')}</strong> jako gospodarz · {hostReviews.count}{' '}
                    {plural(hostReviews.count, ['ocena', 'oceny', 'ocen'])}
                  </p>
                ) : (
                  <p>Gospodarz nie ma jeszcze ocen od kierowców.</p>
                )}
                {hostBio && <p className="spot-owner-bio">{hostBio}</p>}
              </div>
            </section>
          </section>

          {/* RIGHT: booking */}
          <aside className="booking" aria-label="Formularz rezerwacji">
            <div className="booking-head">
              <h2>{isOwnSpot ? 'Twoje miejsce' : 'Zarezerwuj termin'}</h2>
              <span>{formatMoney(price)}/h</span>
            </div>

            {/* Free slots for the next days (availability windows minus reservations) */}
            <div className="free-slots">
              <span className="free-slots-label"><Icon name="calendar" size={16} /> Wolne terminy ({FREE_SLOTS_DAYS} dni)</span>
              {slots === null ? (
                <p className="free-slots-empty">Wczytywanie…</p>
              ) : slots.length === 0 ? (
                <p className="free-slots-empty">Właściciel nie udostępnił wolnych terminów w najbliższych dniach.</p>
              ) : (
                <div className="free-slots-list">
                  {slots.slice(0, 8).map((s) => (
                    <button
                      key={`${s.startDate}-${s.endDate}`}
                      type="button"
                      className="free-slot"
                      disabled={isOwnSpot}
                      onClick={() => { setForm(slotToForm(s)); setSaveErrors([]); }}
                    >
                      {formatSlot(s)}
                    </button>
                  ))}
                  {slots.length > 8 && <span className="free-slots-more">+{slots.length - 8} kolejnych</span>}
                </div>
              )}
            </div>

            {isOwnSpot ? (
              <div className="booking-owner">
                <p>Nie możesz zarezerwować własnego miejsca. Terminami dostępności i ofertą zarządzasz w panelu.</p>
                <Link to="/dashboard" className="btn btn-primary booking-submit">Przejdź do panelu właściciela</Link>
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
                {!errors.time && !fitsSlot && (
                  <p className="booking-note">Wybrany czas wykracza poza wolne terminy — wybierz termin z listy powyżej.</p>
                )}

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
                <p className="booking-paynote">
                  <Icon name="card" size={16} /> Zapłacisz na stronie Przelewy24 (BLIK, karta lub przelew). Masz na to 15 minut — potem rezerwacja wygasa.
                </p>

                {saveErrors.length > 0 && (
                  <div className="alert alert-error" role="alert">
                    {saveErrors.map((m) => <div key={m}>{m}</div>)}
                  </div>
                )}
                {unpaid && (
                  <div className="alert alert-warning" role="alert">
                    <strong>Rezerwacja została utworzona, ale płatność nie wystartowała.</strong>{' '}
                    {unpaid.messages.join(' ')}{' '}
                    {unpaid.reservation.paymentDeadline && <>Zapłać do {formatDateTime(unpaid.reservation.paymentDeadline)} w </>}
                    <Link to="/dashboard">panelu rezerwacji</Link>.
                  </div>
                )}
                {!spot.isAvailable && <p className="booking-note">Właściciel wstrzymał tę ofertę.</p>}

                <button type="submit" className="btn btn-primary booking-submit" disabled={busy || !canReserve}>
                  <Icon name="shield" size={20} />
                  {step === 'reserving' ? 'Tworzenie rezerwacji…'
                    : step === 'paying' ? 'Przekierowanie do płatności…'
                      : isAuthenticated ? `Zarezerwuj i zapłać ${formatMoney(total)}`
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
