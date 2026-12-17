import { useCallback, useEffect, useRef, useState } from 'react';
import { Link } from 'react-router-dom';
import { parkingSpotService } from '../services/parkingSpotService';
import SpotListItem from '../components/SpotListItem';
import AddressSearch from '../components/map/AddressSearch';
import KrakowMap from '../components/map/KrakowMap';
import Icon from '../components/Icon';
import { KRAKOW_CENTER, distanceKm, formatDistance, hasCoordinates } from '../utils/geo';
import {
  defaultTimeWindow, hoursBetween, isTime, minutesToTime, relativeDayText, timeToMinutes, toDateInput, toUtcIso,
} from '../utils/time';
import { getApiError } from '../utils/apiError';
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
  // Last search sent to GET /parking-spots/available; null = browsing all offers.
  const [search, setSearch] = useState(null);

  const addressRef = useRef(null);
  const listRef = useRef(null);
  const requestRef = useRef(0); // ignores responses of outdated requests

  const fetchAll = useCallback(() => {
    const id = ++requestRef.current;
    parkingSpotService.getAll()
      .then((data) => { if (id === requestRef.current) setSpots(data); })
      .catch((err) => {
        if (id === requestRef.current) setError(getApiError(err, 'Nie udało się pobrać miejsc parkingowych.').messages.join(' '));
      })
      .finally(() => { if (id === requestRef.current) setLoading(false); });
  }, []);

  useEffect(fetchAll, [fetchAll]);

  const loadAll = () => {
    setLoading(true);
    setError('');
    fetchAll();
  };

  // ----- derived data -----
  const hasLocation = Boolean(location && !location.pending);
  const reference = hasLocation ? location : KRAKOW_CENTER;

  // With a search the backend already returns only free spots within the radius.
  const nearby = spots.map((spot) => ({
    spot,
    distance: hasCoordinates(spot)
      ? distanceKm(reference, { lat: spot.latitude, lng: spot.longitude })
      : null,
  }));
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

  /** GET /parking-spots/available for the chosen date + hours, optionally around `loc`. */
  const runSearch = (loc) => {
    if (!timesValid) {
      setError('Podaj poprawne godziny — „Do godziny” musi być później niż „Od godziny”.');
      return;
    }
    const id = ++requestRef.current;
    const spec = { date, start, end, location: loc };
    setLoading(true);
    setError('');
    parkingSpotService.getAvailable({
      start: toUtcIso(date, start),
      end: toUtcIso(date, end),
      lat: loc?.lat,
      lng: loc?.lng,
      radius: NEARBY_RADIUS_KM,
    })
      .then((data) => {
        if (id !== requestRef.current) return;
        setSpots(data);
        setSearch(spec);
        setSelectedId(null);
      })
      .catch((err) => {
        if (id === requestRef.current) setError(getApiError(err, 'Nie udało się wyszukać wolnych miejsc.').messages.join(' '));
      })
      .finally(() => { if (id === requestRef.current) setLoading(false); });
    listRef.current?.scrollTo({ top: 0, behavior: 'smooth' });
  };

  // Picking an address (or clicking the map) searches right away; clearing it searches the whole city.
  const handleLocation = (loc) => {
    setLocation(loc);
    if (loc?.pending) return;
    if (loc || search) runSearch(loc);
  };

  const handleSearch = (e) => {
    e.preventDefault();
    const picked = addressRef.current?.submit(); // picks the highlighted suggestion -> handleLocation
    if (!picked) runSearch(hasLocation ? location : null);
  };

  const showAllOffers = () => {
    setSearch(null);
    setLocation(null);
    loadAll();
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
                onSelect={handleLocation}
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
              {search ? (
                <>
                  Wyświetlono <strong>{availableCount}</strong>{' '}
                  {plural(availableCount, ['wolne stanowisko', 'wolne stanowiska', 'wolnych stanowisk'])} na{' '}
                  {relativeDayText(search.date)}, {search.start}–{search.end}
                </>
              ) : (
                <>Wszystkich ofert: <strong>{results.length}</strong> · wybierz termin i kliknij „Szukaj miejsc”</>
              )}
            </p>
          </div>
        </div>
      </section>

      {/* LIST + MAP */}
      <main className="results">
        <section className="results-list" ref={listRef} aria-label="Lista dostępnych miejsc">
          <div className="results-head">
            <h1>{!search ? 'Oferty w Krakowie' : search.location ? 'Wolne miejsca w pobliżu' : 'Wolne miejsca w Krakowie'}</h1>
            <label className="results-sort">
              <span>Sortuj:</span>
              <select value={sort} onChange={(e) => setSort(e.target.value)}>
                {SORTS.map((s) => <option key={s.key} value={s.key}>{s.label}</option>)}
              </select>
            </label>
          </div>

          {search ? (
            <p className="results-context">
              Wolne przez cały termin {relativeDayText(search.date)}, {search.start}–{search.end}
              {search.location && <> · w promieniu {NEARBY_RADIUS_KM} km od: <strong>{search.location.address}</strong></>}
              {search.location && <button type="button" onClick={() => handleLocation(null)}>Cały Kraków</button>}
              <button type="button" onClick={showAllOffers}>Pokaż wszystkie oferty</button>
            </p>
          ) : (
            <p className="results-context">
              Wybierz datę i godziny, a potem kliknij „Szukaj miejsc”, aby zobaczyć tylko miejsca wolne w tym terminie.
            </p>
          )}

          {loading && <div className="spinner-wrapper"><div className="spinner" /></div>}
          {error && <div className="alert alert-error">{error}</div>}

          {!loading && !error && results.length === 0 && (
            <div className="results-empty">
              <Icon name="parking" size={36} strokeWidth={1.5} />
              <p>
                {search?.location
                  ? `Brak wolnych miejsc w promieniu ${NEARBY_RADIUS_KM} km w tym terminie.`
                  : search ? 'Brak wolnych miejsc w tym terminie — spróbuj innych godzin.'
                    : 'Brak ofert spełniających kryteria.'}
              </p>
              {search
                ? <button type="button" className="btn btn-outline btn-sm" onClick={showAllOffers}>Pokaż wszystkie oferty</button>
                : <Link to="/parking-spots/new" className="btn btn-outline btn-sm">Dodaj miejsce</Link>}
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
            onPick={handleLocation}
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
