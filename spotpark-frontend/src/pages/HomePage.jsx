import { useCallback, useEffect, useRef, useState } from 'react';
import { Link } from 'react-router-dom';
import { parkingSpotService } from '../services/parkingSpotService';
import SpotListItem from '../components/SpotListItem';
import AddressSearch from '../components/map/AddressSearch';
import KrakowMap from '../components/map/KrakowMap';
import Icon from '../components/Icon';
import { KRAKOW_CENTER, distanceKm, formatDistance, hasCoordinates } from '../utils/geo';
import {
  defaultTimeWindow, hoursBetween, isTime, minutesToTime, relativeDayText, timeToMinutes, toDateInput,
} from '../utils/time';
import { plural } from '../utils/plural';
import { SPOT_FILTERS, matchesFilter, spotAmenities } from '../utils/spotCategories';
import '../styles/home.css';

const NEARBY_RADIUS_KM = 2;
const SORTS = [
  { key: 'distance', label: 'Najbliżej' },
  { key: 'priceAsc', label: 'Najtańsze' },
  { key: 'priceDesc', label: 'Najdroższe' },
];

const formatMoney = (value) =>
  value.toLocaleString('pl-PL', { minimumFractionDigits: 2, maximumFractionDigits: 2 });

export default function HomePage() {
  const [spots, setSpots] = useState([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState('');

  const [location, setLocation] = useState(null); // { address, lat, lng, pending? }
  const [date, setDate] = useState(() => toDateInput());
  const [{ start, end }, setTimes] = useState(() => defaultTimeWindow());
  const [filter, setFilter] = useState('all');
  const [sort, setSort] = useState('distance');
  const [selectedId, setSelectedId] = useState(null); // chosen via a map pin
  const [hoveredId, setHoveredId] = useState(null); // card under the mouse

  const addressRef = useRef(null);
  const listRef = useRef(null);

  useEffect(() => {
    parkingSpotService.getAll()
      .then(setSpots)
      .catch(() => setError('Nie udało się pobrać miejsc parkingowych. Spróbuj ponownie później.'))
      .finally(() => setLoading(false));
  }, []);

  // ----- derived data -----
  const hasLocation = Boolean(location && !location.pending);
  const reference = hasLocation ? location : KRAKOW_CENTER;

  const withDistance = spots.map((spot) => ({
    spot,
    distance: hasCoordinates(spot)
      ? distanceKm(reference, { lat: spot.latitude, lng: spot.longitude })
      : null,
  }));
  const nearby = hasLocation
    ? withDistance.filter((x) => x.distance != null && x.distance <= NEARBY_RADIUS_KM)
    : withDistance;
  const results = nearby
    .filter((x) => matchesFilter(x.spot, filter))
    .sort((a, b) => {
      if (sort === 'priceAsc') return a.spot.pricePerHour - b.spot.pricePerHour;
      if (sort === 'priceDesc') return b.spot.pricePerHour - a.spot.pricePerHour;
      return (a.distance ?? Infinity) - (b.distance ?? Infinity);
    });

  const selected = results.find((x) => x.spot.id === selectedId) ?? results[0] ?? null;
  const availableCount = results.filter((x) => x.spot.isAvailable).length;

  const timesValid = isTime(start) && isTime(end) && timeToMinutes(end) > timeToMinutes(start);
  const hours = timesValid ? hoursBetween(start, end) : 0;
  const reserveQuery = timesValid ? `?start=${date}T${start}&end=${date}T${end}` : '';
  const dayText = relativeDayText(date);

  // ----- handlers -----
  const normalizeTimes = () => {
    setTimes(({ start: s, end: e }) => {
      const fallback = defaultTimeWindow();
      const startValue = isTime(s) ? s : fallback.start;
      let endValue = isTime(e) ? e : fallback.end;
      if (timeToMinutes(endValue) <= timeToMinutes(startValue)) {
        endValue = minutesToTime(Math.min(timeToMinutes(startValue) + 120, 23 * 60 + 59));
      }
      return { start: startValue, end: endValue };
    });
  };

  const selectSpot = useCallback((id) => {
    setSelectedId(id);
    document.getElementById(`spot-${id}`)?.scrollIntoView({ behavior: 'smooth', block: 'nearest' });
  }, []);

  const handleSearch = (e) => {
    e.preventDefault();
    addressRef.current?.submit();
    listRef.current?.scrollTo({ top: 0, behavior: 'smooth' });
  };

  return (
    <div className="search-screen">
      {/* SEARCH & FILTER BAR */}
      <section className="filter-bar" aria-label="Wyszukiwanie i filtry">
        <div className="filter-bar-inner">
          <form className="filter-grid" onSubmit={handleSearch}>
            <div className="filter-location">
              <AddressSearch
                ref={addressRef}
                variant="labeled"
                label="Lokalizacja w Krakowie"
                selectedAddress={location?.address}
                onSelect={setLocation}
              />
            </div>

            <label className="filter-field">
              <span>Data</span>
              <input
                type="date"
                value={date}
                min={toDateInput()}
                onChange={(e) => e.target.value && setDate(e.target.value)}
              />
            </label>

            <label className="filter-field">
              <span>Od godziny</span>
              <input
                type="time"
                value={start}
                onChange={(e) => setTimes((t) => ({ ...t, start: e.target.value }))}
                onBlur={normalizeTimes}
                required
              />
            </label>

            <label className="filter-field">
              <span>Do godziny</span>
              <input
                type="time"
                value={end}
                onChange={(e) => setTimes((t) => ({ ...t, end: e.target.value }))}
                onBlur={normalizeTimes}
                required
              />
            </label>

            <button type="submit" className="btn btn-primary filter-submit">
              <Icon name="search" size={20} strokeWidth={2.2} /> Szukaj miejsc
            </button>
          </form>

          <div className="filter-row">
            <div className="filter-chips" role="group" aria-label="Filtry typu miejsca">
              {SPOT_FILTERS.map((f) => (
                <button
                  key={f.key}
                  type="button"
                  className={`filter-chip${filter === f.key ? ' filter-chip-active' : ''}`}
                  aria-pressed={filter === f.key}
                  onClick={() => setFilter(f.key)}
                >
                  {f.key === 'all' ? `${f.label} (${nearby.length})` : f.label}
                </button>
              ))}
            </div>
            <p className="filter-summary">
              Wyświetlono <strong>{availableCount}</strong>{' '}
              {plural(availableCount, ['wolne stanowisko', 'wolne stanowiska', 'wolnych stanowisk'])} na {dayText}
              {timesValid && `, ${start}–${end}`}
            </p>
          </div>
        </div>
      </section>

      {/* LIST + MAP */}
      <main className="results">
        <section className="results-list" ref={listRef} aria-label="Lista dostępnych miejsc">
          <div className="results-head">
            <h1>{hasLocation ? 'Wolne miejsca w pobliżu' : 'Wolne miejsca w Krakowie'}</h1>
            <label className="results-sort">
              <span>Sortuj:</span>
              <select value={sort} onChange={(e) => setSort(e.target.value)}>
                {SORTS.map((s) => <option key={s.key} value={s.key}>{s.label}</option>)}
              </select>
            </label>
          </div>

          {hasLocation && (
            <p className="results-context">
              W promieniu {NEARBY_RADIUS_KM} km od: <strong>{location.address}</strong>{' '}
              <button type="button" onClick={() => setLocation(null)}>Pokaż cały Kraków</button>
            </p>
          )}

          {loading && <div className="spinner-wrapper"><div className="spinner" /></div>}
          {error && <div className="alert alert-error">{error}</div>}

          {!loading && !error && results.length === 0 && (
            <div className="results-empty">
              <Icon name="parking" size={36} strokeWidth={1.5} />
              <p>
                {hasLocation
                  ? `Brak miejsc w promieniu ${NEARBY_RADIUS_KM} km spełniających kryteria.`
                  : 'Brak miejsc spełniających kryteria.'}
              </p>
              <Link to="/parking-spots/new" className="btn btn-outline btn-sm">Dodaj miejsce</Link>
            </div>
          )}

          <div className="results-cards">
            {results.map(({ spot, distance }) => (
              <SpotListItem
                key={spot.id}
                spot={spot}
                distanceText={distance != null
                  ? `${formatDistance(distance)} ${hasLocation ? 'od celu' : 'od centrum'}`
                  : null}
                selected={selected?.spot.id === spot.id}
                onHover={setHoveredId}
                reserveQuery={reserveQuery}
              />
            ))}
          </div>
        </section>

        <section className="results-map" aria-label="Mapa miejsc parkingowych w Krakowie">
          <KrakowMap
            spots={results.map((x) => x.spot)}
            selected={location}
            onPick={setLocation}
            activeId={hoveredId ?? selected?.spot.id ?? null}
            onSpotSelect={selectSpot}
          />

          {selected && (
            <PreviewCard
              spot={selected.spot}
              hours={hours}
              timeRange={timesValid ? `${start}–${end}` : null}
              reserveQuery={reserveQuery}
            />
          )}
        </section>
      </main>
    </div>
  );
}

function PreviewCard({ spot, hours, timeRange, reserveQuery }) {
  const price = Number(spot.pricePerHour);
  const photo = spot.imageUrls?.[0];
  const meta = [spot.address, spotAmenities(spot)[0], timeRange].filter(Boolean).join(' • ');

  return (
    <div className="preview-card">
      <div className="preview-card-photo">
        {photo ? <img src={photo} alt="" /> : <Icon name="parking" size={32} strokeWidth={1.5} />}
      </div>
      <div className="preview-card-body">
        <div className="preview-card-top">
          <span className="status-badge">Wybrane</span>
          <span className="preview-card-price">
            {hours > 0
              ? `${formatMoney(price * hours)} zł / ${hours.toLocaleString('pl-PL')} godz.`
              : `${price.toLocaleString('pl-PL')} zł/h`}
          </span>
        </div>
        <h3>{spot.title}</h3>
        <p>{meta}</p>
      </div>
      <Link
        to={`/parking-spots/${spot.id}${reserveQuery}`}
        className={`btn btn-primary preview-card-cta${spot.isAvailable ? '' : ' btn-disabled'}`}
      >
        Zarezerwuj
      </Link>
    </div>
  );
}
