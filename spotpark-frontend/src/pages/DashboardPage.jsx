import { useCallback, useEffect, useState } from 'react';
import { Link, useSearchParams } from 'react-router-dom';
import { useAuth } from '../hooks/useAuth';
import { reservationService, RESERVATION_STATUS } from '../services/reservationService';
import { paymentService, PAYMENT_STATUS } from '../services/paymentService';
import { getApiError } from '../utils/apiError';
import { currentMonthLabel, formatDateTime, formatRange } from '../utils/time';
import Icon from '../components/Icon';
import OwnerOverview from '../components/OwnerOverview';
import ProfileSettings from '../components/ProfileSettings';
import ReviewForm from '../components/ReviewForm';
import { StarRating } from '../components/Stars';
import { useMyReviews } from '../hooks/useLocalData';
import '../styles/dashboard.css';

const STATUS = {
  [RESERVATION_STATUS.Pending]: { label: 'Oczekuje na płatność', tone: 'warning' },
  [RESERVATION_STATUS.Confirmed]: { label: 'Potwierdzona', tone: 'success' },
  [RESERVATION_STATUS.Cancelled]: { label: 'Anulowana', tone: 'muted' },
  [RESERVATION_STATUS.Completed]: { label: 'Zakończona', tone: 'info' },
};
const formatMoney = (value) =>
  `${Number(value).toLocaleString('pl-PL', { minimumFractionDigits: 2, maximumFractionDigits: 2 })} zł`;

export default function DashboardPage() {
  const { isOwner } = useAuth();
  const [searchParams, setSearchParams] = useSearchParams();

  const tabs = [
    isOwner && { key: 'overview', label: 'Przegląd', icon: 'parking' },
    { key: 'reservations', label: isOwner ? 'Moje rezerwacje (jako kierowca)' : 'Moje rezerwacje', icon: 'calendar' },
    { key: 'profile', label: 'Profil', icon: 'user' },
  ].filter(Boolean);
  const requested = searchParams.get('tab');
  const tab = tabs.some((t) => t.key === requested) ? requested : tabs[0].key;

  return (
    <div className="dash">
      <div className="dash-inner">
        <header className="dash-header">
          <div>
            <h1>{isOwner ? 'Panel właściciela' : 'Moje konto'}</h1>
            <p>
              {isOwner
                ? 'Zarządzaj dostępnością swoich miejsc parkingowych i monitoruj bieżące rezerwacje kierowców.'
                : 'Tu znajdziesz swoje rezerwacje, płatności i dane konta.'}
            </p>
          </div>
          <span className="dash-month">{currentMonthLabel()}</span>
        </header>

        <nav className="dash-tabs" aria-label="Sekcje panelu">
          {tabs.map((t) => (
            <button
              key={t.key}
              type="button"
              className={`dash-tab${tab === t.key ? ' dash-tab-active' : ''}`}
              onClick={() => setSearchParams({ tab: t.key }, { replace: true })}
            >
              <Icon name={t.icon} size={18} /> {t.label}
            </button>
          ))}
        </nav>

        {tab === 'overview' && <OwnerOverview />}
        {tab === 'reservations' && <ReservationsTab />}
        {tab === 'profile' && <ProfileSettings />}
      </div>
    </div>
  );
}

/* ============================ Reservations ============================ */

function ReservationsTab() {
  const [reservations, setReservations] = useState(null);
  const [loadedAt, setLoadedAt] = useState(0);
  const [errors, setErrors] = useState([]);
  const [busyId, setBusyId] = useState(null);
  const [confirmId, setConfirmId] = useState(null);
  const [rowErrors, setRowErrors] = useState({});
  const [reviewId, setReviewId] = useState(null); // reservation whose review form is open
  const { user } = useAuth();
  const myReviews = useMyReviews(user?.id);

  // Unpaid reservations get cancelled automatically after the deadline, so reload on every visit.
  const load = useCallback(() => {
    reservationService.getMy()
      .then((list) => {
        setReservations([...list].sort((a, b) => new Date(b.createdAt) - new Date(a.createdAt)));
        setLoadedAt(Date.now());
        setErrors([]);
      })
      .catch((err) => setErrors(getApiError(err, 'Nie udało się pobrać rezerwacji.').messages));
  }, []);

  useEffect(load, [load]);

  const pay = async (r) => {
    setBusyId(r.id);
    setRowErrors((e) => ({ ...e, [r.id]: null }));
    try {
      const payment = await paymentService.start(r.id);
      if (payment.redirectUrl) window.location.href = payment.redirectUrl;
      else window.location.assign(`/payments/return?paymentId=${payment.id}`);
    } catch (err) {
      setRowErrors((e) => ({ ...e, [r.id]: getApiError(err, 'Nie udało się rozpocząć płatności.').messages.join(' ') }));
      setBusyId(null);
    }
  };

  const cancel = async (r) => {
    setBusyId(r.id);
    try {
      await reservationService.cancel(r.id);
      setConfirmId(null);
      load();
    } catch (err) {
      setRowErrors((e) => ({ ...e, [r.id]: getApiError(err, 'Nie udało się anulować rezerwacji.').messages.join(' ') }));
    } finally {
      setBusyId(null);
    }
  };

  if (errors.length) return <div className="alert alert-error">{errors.join(' ')}</div>;
  if (!reservations) return <div className="spinner-wrapper"><div className="spinner" /></div>;
  if (!reservations.length) {
    return (
      <EmptyState icon="calendar" title="Nie masz jeszcze rezerwacji" text="Znajdź wolne miejsce na mapie i zarezerwuj je na kilka godzin.">
        <Link to="/" className="btn btn-primary">Szukaj miejsca</Link>
      </EmptyState>
    );
  }

  const active = reservations.filter((r) => r.status === RESERVATION_STATUS.Pending || r.status === RESERVATION_STATUS.Confirmed);
  const history = reservations.filter((r) => !active.includes(r));

  const renderRow = (r) => {
    const status = STATUS[r.status] ?? { label: 'Nieznany', tone: 'muted' };
    const deadlineOk = r.paymentDeadline && new Date(r.paymentDeadline).getTime() > loadedAt;
    const canPay = r.status === RESERVATION_STATUS.Pending && deadlineOk;
    const canCancel = r.status === RESERVATION_STATUS.Pending || r.status === RESERVATION_STATUS.Confirmed;
    // Paid or finished stays can be rated (spot + host).
    const canReview = r.status === RESERVATION_STATUS.Confirmed || r.status === RESERVATION_STATUS.Completed;
    const given = myReviews[r.id];
    return (
      <article key={r.id} className="dash-row">
        <div className="dash-row-main">
          <div className="dash-row-top">
            <h3><Link to={`/parking-spots/${r.parkingSpotId}`}>{r.parkingSpotTitle}</Link></h3>
            <span className={`pill pill-${status.tone}`}>{status.label}</span>
          </div>
          <p className="dash-row-sub">{r.parkingSpotAddress}</p>
          <p className="dash-row-meta">
            <Icon name="clock" size={15} /> {formatRange(r.startDate, r.endDate)}
            <span className="dash-dot">•</span>
            <strong>{formatMoney(r.totalCost)}</strong>
          </p>
          {r.status === RESERVATION_STATUS.Pending && (
            <p className={`dash-row-note${deadlineOk ? '' : ' dash-row-note-late'}`}>
              {deadlineOk
                ? <>Oczekuje na płatność do <strong>{formatDateTime(r.paymentDeadline)}</strong>.</>
                : 'Termin płatności minął — rezerwacja zostanie za chwilę anulowana.'}
              {r.paymentStatus === PAYMENT_STATUS.Failed && ' Poprzednia próba płatności się nie powiodła.'}
              {r.paymentStatus === PAYMENT_STATUS.Pending && ' Płatność została rozpoczęta.'}
            </p>
          )}
          {rowErrors[r.id] && <p className="dash-row-error">{rowErrors[r.id]}</p>}
          {given?.spot && reviewId !== r.id && (
            <p className="rating-chip">
              Twoja ocena miejsca: <StarRating value={given.spot.rating} size={14} />
              {given.host && <> · gospodarza: <StarRating value={given.host.rating} size={14} /></>}
            </p>
          )}
          {reviewId === r.id && (
            <ReviewForm reservation={r} existing={given} onDone={() => setReviewId(null)} />
          )}
        </div>

        <div className="dash-row-actions">
          {confirmId === r.id ? (
            <div className="dash-confirm">
              <span>
                Anulować rezerwację?
                {r.status === RESERVATION_STATUS.Confirmed && ' Zwroty za opłacone rezerwacje nie są jeszcze obsługiwane.'}
              </span>
              <div>
                <button type="button" className="btn btn-sm dash-danger" disabled={busyId === r.id} onClick={() => cancel(r)}>Tak, anuluj</button>
                <button type="button" className="btn btn-outline btn-sm" onClick={() => setConfirmId(null)}>Nie</button>
              </div>
            </div>
          ) : (
            <>
              {canPay && (
                <button type="button" className="btn btn-primary btn-sm" disabled={busyId === r.id} onClick={() => pay(r)}>
                  <Icon name="card" size={16} /> {busyId === r.id ? 'Przekierowanie…' : 'Zapłać'}
                </button>
              )}
              {canReview && reviewId !== r.id && (
                <button type="button" className="btn btn-outline btn-sm" onClick={() => setReviewId(r.id)}>
                  <Icon name="star" size={16} /> {given?.spot ? 'Edytuj opinię' : 'Oceń pobyt'}
                </button>
              )}
              {canCancel && (
                <button type="button" className="btn btn-outline btn-sm" onClick={() => setConfirmId(r.id)}>Anuluj</button>
              )}
            </>
          )}
        </div>
      </article>
    );
  };

  return (
    <div className="dash-section">
      <div className="dash-section-head">
        <h2>Aktywne <span>{active.length}</span></h2>
        <button type="button" className="btn btn-ghost btn-sm" onClick={load}><Icon name="locate" size={16} /> Odśwież</button>
      </div>
      {active.length ? <div className="dash-list">{active.map(renderRow)}</div> : <p className="dash-muted">Brak aktywnych rezerwacji.</p>}
      {history.length > 0 && (
        <>
          <div className="dash-section-head"><h2>Historia <span>{history.length}</span></h2></div>
          <div className="dash-list dash-list-history">{history.map(renderRow)}</div>
        </>
      )}
    </div>
  );
}

function EmptyState({ icon, title, text, children }) {
  return (
    <div className="dash-empty">
      <span className="dash-empty-icon"><Icon name={icon} size={28} /></span>
      <h2>{title}</h2>
      <p>{text}</p>
      {children}
    </div>
  );
}
