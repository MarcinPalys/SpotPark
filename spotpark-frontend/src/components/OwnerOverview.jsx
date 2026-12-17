import { useCallback, useEffect, useState } from 'react';
import { Link } from 'react-router-dom';
import { parkingSpotService } from '../services/parkingSpotService';
import { loadOwnerBookings } from '../services/ownerBookings';
import { getApiError } from '../utils/apiError';
import { totalMs } from '../utils/intervals';
import { formatTime, shortDayLabel } from '../utils/time';
import { plural } from '../utils/plural';
import { spotAmenities, spotDetails } from '../utils/spotCategories';
import AvailabilityManager from './AvailabilityManager';
import Icon from './Icon';

// Layout from the owner-panel design (Stitch), SpotPark colours.
// There is no API with the reservations of the owner's spots yet, so the numbers are computed from
// availability windows minus free slots (= booked periods) for the next HORIZON_DAYS days.
const HORIZON_DAYS = 30;
const HOUR = 3600 * 1000;

const formatMoney = (value) =>
  `${value.toLocaleString('pl-PL', { minimumFractionDigits: 2, maximumFractionDigits: 2 })} zł`;

export default function OwnerOverview() {
  const [data, setData] = useState(null); // { spots, stats, loadedAt }
  const [errors, setErrors] = useState([]);
  const [editingId, setEditingId] = useState(null);

  const reload = useCallback(() => {
    loadOwnerBookings(HORIZON_DAYS)
      .then((d) => { setData(d); setErrors([]); })
      .catch((err) => setErrors(getApiError(err, 'Nie udało się pobrać Twoich stanowisk.').messages));
  }, []);

  useEffect(reload, [reload]);

  if (errors.length) return <div className="alert alert-error">{errors.join(' ')}</div>;
  if (!data) return <div className="spinner-wrapper"><div className="spinner" /></div>;

  const { spots, stats, loadedAt } = data;
  const updateSpot = (updated) => setData((d) => ({ ...d, spots: d.spots.map((s) => (s.id === updated.id ? updated : s)) }));
  const removeSpot = (id) => setData((d) => ({ ...d, spots: d.spots.filter((s) => s.id !== id) }));

  // ----- statistics -----
  const bookings = spots
    .flatMap((spot) => (stats[spot.id]?.booked ?? []).map((b) => ({ ...b, spot })))
    .sort((a, b) => a.start - b.start);
  const revenue = bookings.reduce((sum, b) => sum + ((b.end - b.start) / HOUR) * Number(b.spot.pricePerHour), 0);
  const offeredMs = spots.reduce((sum, s) => sum + (stats[s.id]?.offeredMs ?? 0), 0);
  const bookedMs = totalMs(bookings);
  const utilization = offeredMs > 0 ? Math.round((bookedMs / offeredMs) * 100) : 0;
  const activeSpots = spots.filter((s) => s.isAvailable).length;
  const ongoing = bookings.find((b) => b.start <= loadedAt && loadedAt < b.end);
  const next = bookings.find((b) => b.start > loadedAt);

  return (
    <div className="op">
      {/* Stat cards */}
      <section className="op-stats" aria-label="Podsumowanie">
        <StatCard icon="wallet" title={`Przychód z rezerwacji (${HORIZON_DAYS} dni)`} value={formatMoney(revenue)}
          note={`${Math.round(bookedMs / HOUR)} zarezerwowanych godzin w najbliższych ${HORIZON_DAYS} dniach`} />
        <StatCard icon="calendar" title="Aktywne i nadchodzące rezerwacje" value={String(bookings.length)}
          note={ongoing
            ? `Trwa rezerwacja do ${formatTime(new Date(ongoing.end).toISOString())}`
            : next ? `Najbliższy wjazd ${shortDayLabel(next.start).toLowerCase()} o ${formatTime(new Date(next.start).toISOString())}`
              : 'Brak nadchodzących rezerwacji'} />
        <StatCard icon="clock" title="Wykorzystanie czasu dostępności" value={`${utilization}%`}
          note={`${activeSpots} ${plural(activeSpots, ['aktywne stanowisko', 'aktywne stanowiska', 'aktywnych stanowisk'])} w Krakowie`} />
      </section>

      {/* Spots */}
      <section className="op-section">
        <div className="op-section-head">
          <h2>Twoje stanowiska</h2>
          <Link to="/parking-spots/new" className="op-link">+ Dodaj kolejne</Link>
        </div>
        {spots.length === 0 ? (
          <div className="op-empty">
            <p>Nie masz jeszcze żadnych stanowisk.</p>
            <Link to="/parking-spots/new" className="btn btn-primary btn-sm">Dodaj pierwsze miejsce</Link>
          </div>
        ) : (
          <div className="op-spots">
            {spots.map((spot) => (
              <SpotTile
                key={spot.id}
                spot={spot}
                editing={editingId === spot.id}
                onEdit={() => setEditingId((id) => (id === spot.id ? null : spot.id))}
                onChange={updateSpot}
                onDelete={() => removeSpot(spot.id)}
                onScheduleChange={reload}
              />
            ))}
          </div>
        )}
      </section>

      {/* Reservations of the owner's spots */}
      <section className="op-section">
        <div className="op-section-head">
          <h2>Nadchodzące rezerwacje</h2>
          <span className="op-muted">najbliższe {HORIZON_DAYS} dni</span>
        </div>
        <div className="op-table-wrap">
          <table className="op-table">
            <thead>
              <tr>
                <th>Kierowca i pojazd</th>
                <th>Stanowisko</th>
                <th>Termin wynajmu</th>
                <th>Status</th>
                <th className="op-right">Wypłata</th>
              </tr>
            </thead>
            <tbody>
              {bookings.length === 0 ? (
                <tr><td colSpan={5} className="op-table-empty">Brak rezerwacji w najbliższych {HORIZON_DAYS} dniach.</td></tr>
              ) : bookings.slice(0, 12).map((b) => {
                const number = spotDetails(b.spot).number;
                const live = b.start <= loadedAt && loadedAt < b.end;
                const payout = ((b.end - b.start) / HOUR) * Number(b.spot.pricePerHour);
                return (
                  <tr key={`${b.spot.id}-${b.start}`}>
                    <td className="op-muted" title="Dane kierowcy pojawią się, gdy API udostępni rezerwacje Twoich miejsc">—</td>
                    <td className="op-spot-cell">{b.spot.title.split(' — ')[0]}{number && ` #${number}`}</td>
                    <td>{shortDayLabel(b.start)}, {formatTime(new Date(b.start).toISOString())}–{formatTime(new Date(b.end).toISOString())}</td>
                    <td><span className={`op-status ${live ? 'op-status-live' : 'op-status-wait'}`}>{live ? 'W trakcie' : 'Oczekuje na wjazd'}</span></td>
                    <td className="op-right op-mono">{formatMoney(payout)}</td>
                  </tr>
                );
              })}
            </tbody>
          </table>
        </div>
        <p className="op-footnote">
          Terminy wyliczone z Twoich okien dostępności i wolnych terminów. Dane kierowców, numery rejestracyjne
          i status płatności pojawią się po dodaniu w API listy rezerwacji Twoich miejsc.
        </p>
      </section>
    </div>
  );
}

function StatCard({ icon, title, value, note }) {
  return (
    <div className="op-stat">
      <div className="op-stat-top">
        <span>{title}</span>
        <Icon name={icon} size={18} />
      </div>
      <strong>{value}</strong>
      <small>{note}</small>
    </div>
  );
}

function SpotTile({ spot, editing, onEdit, onChange, onDelete, onScheduleChange }) {
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState('');
  const [price, setPrice] = useState(String(spot.pricePerHour).replace('.', ','));
  const [confirmDelete, setConfirmDelete] = useState(false);

  const details = spotDetails(spot);
  const access = spotAmenities(spot)[1] ?? details.access;
  const meta = [details.number && `Stanowisko #${details.number}`, access].filter(Boolean).join(' • ') || spot.address;
  const photo = spot.imageUrls?.[0];

  const save = async (changes) => {
    setBusy(true);
    setError('');
    try {
      const updated = await parkingSpotService.update(spot.id, {
        title: spot.title,
        description: spot.description,
        address: spot.address,
        pricePerHour: spot.pricePerHour,
        isAvailable: spot.isAvailable,
        ...changes,
      });
      onChange(updated);
    } catch (err) {
      setError(getApiError(err, 'Nie udało się zapisać zmian.').messages.join(' '));
    } finally {
      setBusy(false);
    }
  };

  const savePrice = (e) => {
    e.preventDefault();
    const value = Number(price.replace(',', '.'));
    if (!(value >= 0.01 && value <= 1000)) {
      setError('Podaj stawkę od 0,01 do 1000 zł.');
      return;
    }
    save({ pricePerHour: Math.round(value * 100) / 100 });
  };

  const remove = async () => {
    setBusy(true);
    try {
      await parkingSpotService.remove(spot.id);
      onDelete();
    } catch (err) {
      setError(getApiError(err, 'Nie udało się usunąć miejsca.').messages.join(' '));
      setBusy(false);
    }
  };

  return (
    <article className={`op-spot${editing ? ' op-spot-editing' : ''}`}>
      <div className="op-spot-main">
        <div className="op-spot-photo">
          {photo ? <img src={photo} alt="" /> : <Icon name="parking" size={34} strokeWidth={1.5} />}
        </div>
        <div className="op-spot-body">
          <div className="op-spot-top">
            <h3><Link to={`/parking-spots/${spot.id}`}>{spot.title}</Link></h3>
            <span className={`op-badge${spot.isAvailable ? '' : ' op-badge-off'}`}>{spot.isAvailable ? 'Aktywne' : 'Wstrzymane'}</span>
          </div>
          <p className="op-spot-meta">{meta}</p>
          <p className="op-spot-price">
            {formatMoney(Number(spot.pricePerHour)).replace(' zł', ' zł/h')}
            {details.availability && <> • {details.availability}</>}
          </p>
        </div>
      </div>

      {error && <p className="op-error">{error}</p>}

      <div className="op-spot-actions">
        <button type="button" className="op-btn op-btn-soft" disabled={busy} onClick={() => save({ isAvailable: !spot.isAvailable })}>
          {spot.isAvailable ? 'Wstrzymaj wynajem' : 'Wznów wynajem'}
        </button>
        <button type="button" className="op-btn op-btn-outline" onClick={onEdit} aria-expanded={editing}>
          {editing ? 'Zamknij edycję' : 'Edytuj grafik i cenę'}
        </button>
      </div>

      {editing && (
        <div className="op-editor">
          <form className="op-price-form" onSubmit={savePrice}>
            <label>
              <span>Stawka za godzinę</span>
              <span className="op-suffix">
                <input value={price} inputMode="decimal" onChange={(e) => setPrice(e.target.value.replace(/[^\d.,]/g, ''))} />
                <em>zł / h</em>
              </span>
            </label>
            <button type="submit" className="btn btn-primary btn-sm" disabled={busy}>Zapisz cenę</button>
          </form>

          <AvailabilityManager spotId={spot.id} onChange={onScheduleChange} />

          <div className="op-danger-zone">
            {confirmDelete ? (
              <>
                <span>Usunąć to stanowisko na stałe?</span>
                <button type="button" className="btn btn-sm dash-danger" disabled={busy} onClick={remove}>Tak, usuń</button>
                <button type="button" className="btn btn-outline btn-sm" onClick={() => setConfirmDelete(false)}>Nie</button>
              </>
            ) : (
              <button type="button" className="btn btn-ghost btn-sm dash-danger-text" onClick={() => setConfirmDelete(true)}>Usuń stanowisko</button>
            )}
          </div>
        </div>
      )}
    </article>
  );
}
