import { useEffect, useRef, useState } from 'react';
import { Link, useNavigate } from 'react-router-dom';
import { parkingSpotService } from '../services/parkingSpotService';
import { availabilityService } from '../services/availabilityService';
import AddressSearch from '../components/map/AddressSearch';
import Icon from '../components/Icon';
import { compressImage } from '../utils/image';
import { getApiError } from '../utils/apiError';
import { isTime, timeToMinutes, toDateInput } from '../utils/time';
import '../styles/add-spot.css';

// Based on the Google Stitch design "nazwa1" (Dodaj miejsce parkingowe), in SpotPark colours,
// widened into a two-column layout: form on the left, live summary + publish on the right.

const DRAFT_KEY = 'spotpark.addSpotDraft';

const DISTRICTS = [
  'Stare Miasto', 'Kazimierz', 'Grzegórzki', 'Prądnik Czerwony', 'Prądnik Biały', 'Krowodrza', 'Bronowice',
  'Zwierzyniec', 'Dębniki', 'Łagiewniki-Borek Fałęcki', 'Swoszowice', 'Podgórze Duchackie', 'Bieżanów-Prokocim',
  'Podgórze', 'Czyżyny', 'Mistrzejowice', 'Bieńczyce', 'Wzgórza Krzesławickie', 'Nowa Huta',
];

const SPOT_TYPES = [
  { key: 'garage', icon: 'car', title: 'Garaż podziemny', text: 'Zadaszone stanowisko w hali', short: 'Garaż' },
  { key: 'block', icon: 'building', title: 'Pod blokiem', text: 'Zewnętrzne, za szlabanem', short: 'Pod blokiem' },
  { key: 'courtyard', icon: 'home', title: 'Prywatne podwórze', text: 'Za bramą posesji / kamienicy', short: 'Podwórze' },
];

const ACCESS_METHODS = [
  { key: 'gsm', label: 'Szlaban otwierany telefonem (GSM)', tag: 'Szlaban GSM' },
  { key: 'pin', label: 'Jednorazowy kod PIN do bramy', tag: 'Kod do bramy' },
  { key: 'remote', label: 'Odbiór pilota na portierni / w skrytce', tag: 'Brama na pilota' },
];

const DAYS = ['Pon', 'Wt', 'Śr', 'Czw', 'Pt', 'Sob', 'Nd'];
const PRICE_PRESETS = [6, 8, 10, 12];
// How far ahead availability windows are created after publishing (one window per day).
const PUBLISH_PERIODS = [
  { weeks: 2, label: '2 tygodnie' },
  { weeks: 4, label: '4 tygodnie' },
  { weeks: 8, label: '8 tygodni' },
  { weeks: 12, label: '3 miesiące' },
];
// Limits enforced by the backend (POST /api/parking-spots).
const LIMITS = { title: 100, address: 200, description: 2000, priceMin: 0.01, priceMax: 1000 };
const WINDOW_CONCURRENCY = 3;
const WEEKS_PER_MONTH = 4.33;
const ASSUMED_OCCUPANCY = 0.44; // share of free hours that actually get booked (rough estimate)

const EMPTY_DRAFT = {
  location: null, // { address, lat, lng } — set by picking an address suggestion
  district: '',
  type: 'garage',
  spotNumber: '',
  access: 'gsm',
  price: '8',
  days: [0, 1, 2, 3, 4],
  from: '08:00',
  to: '18:00',
  weeks: 4,
};

/**
 * Turns the weekly schedule into availability windows for the next `weeks` weeks:
 * one window per selected day (from–to, local time). "00:00–23:59" means the whole day, and
 * whole days that follow each other are merged (touching windows count as one for the backend).
 * Windows that have already ended are skipped (the backend rejects them).
 */
function buildWindows({ days, from, to, weeks }) {
  const windows = [];
  const now = new Date();
  const day = new Date(now);
  day.setHours(0, 0, 0, 0);
  const wholeDay = from === '00:00' && to === '23:59';

  for (let i = 0; i < weeks * 7; i += 1, day.setDate(day.getDate() + 1)) {
    const weekday = (day.getDay() + 6) % 7; // Monday = 0
    if (!days.includes(weekday)) continue;
    const date = toDateInput(day);
    const start = new Date(`${date}T${from}`);
    const end = wholeDay ? new Date(start.getTime() + 24 * 3600 * 1000) : new Date(`${date}T${to}`);
    if (end <= now) continue;

    const previous = windows.at(-1);
    if (previous && previous.end.getTime() === start.getTime()) previous.end = end;
    else windows.push({ start, end });
  }
  return windows.map((w) => ({ startDate: w.start.toISOString(), endDate: w.end.toISOString() }));
}

/** Runs async tasks with a small concurrency limit; returns the number of failures. */
async function runLimited(tasks, limit, onProgress) {
  let next = 0;
  let done = 0;
  let failed = 0;
  const worker = async () => {
    while (next < tasks.length) {
      const task = tasks[next];
      next += 1;
      try {
        await task();
      } catch {
        failed += 1;
      }
      done += 1;
      onProgress(done);
    }
  };
  await Promise.all(Array.from({ length: Math.min(limit, tasks.length) }, worker));
  return failed;
}

function loadDraft() {
  try {
    const saved = JSON.parse(localStorage.getItem(DRAFT_KEY) ?? 'null');
    return saved ? { ...EMPTY_DRAFT, ...saved, location: saved.location?.pending ? null : saved.location } : EMPTY_DRAFT;
  } catch {
    return EMPTY_DRAFT;
  }
}

function clearDraft() {
  try {
    localStorage.removeItem(DRAFT_KEY);
  } catch {
    // ignore
  }
}

/** [0,1,2,3,4] -> "Pon–Pt", all days -> "codziennie", otherwise "Pon, Śr, Sob". */
function formatDays(days) {
  const sorted = [...days].sort((a, b) => a - b);
  if (!sorted.length) return 'brak dni';
  if (sorted.length === 7) return 'codziennie';
  const consecutive = sorted.every((d, i) => i === 0 || d === sorted[i - 1] + 1);
  if (consecutive && sorted.length > 2) return `${DAYS[sorted[0]]}–${DAYS[sorted.at(-1)]}`;
  return sorted.map((d) => DAYS[d]).join(', ');
}

const streetOf = (address) => address.split(',')[0].replace(/^ul\.\s*/i, '').trim();

const formatMoney = (value) =>
  `${value.toLocaleString('pl-PL', { minimumFractionDigits: 2, maximumFractionDigits: 2 })} zł`;

function StepHead({ number, title, text }) {
  return (
    <div className="sp-step-head">
      <span className="sp-step-number">{number}</span>
      <div>
        <h2>{title}</h2>
        <p>{text}</p>
      </div>
    </div>
  );
}

export default function AddParkingSpotPage() {
  const navigate = useNavigate();

  const [draft, setDraft] = useState(loadDraft);
  const [prevLocation, setPrevLocation] = useState(draft.location);
  const [photo, setPhoto] = useState(null); // JPEG data URL (not part of the draft — too large)
  const [photoError, setPhotoError] = useState('');
  const [submitted, setSubmitted] = useState(false);
  const [saving, setSaving] = useState(false);
  const [saveErrors, setSaveErrors] = useState([]);
  const [progress, setProgress] = useState(null); // { done, total } while sending availability windows
  const fileRef = useRef(null);

  const update = (patch) => setDraft((d) => ({ ...d, ...patch }));
  const { location } = draft;

  // Auto-fill the district from the chosen address.
  if (location !== prevLocation) {
    setPrevLocation(location);
    if (location) {
      const found = DISTRICTS.find((name) => location.address.toLowerCase().includes(name.toLowerCase()));
      if (found && found !== draft.district) update({ district: found });
    }
  }

  // Autosave the draft on every change.
  useEffect(() => {
    try {
      localStorage.setItem(DRAFT_KEY, JSON.stringify(draft));
    } catch {
      // storage unavailable — the draft is only a convenience
    }
  }, [draft]);

  // ----- derived -----
  const priceValue = Number(String(draft.price).replace(',', '.'));
  const timesValid = isTime(draft.from) && isTime(draft.to) && timeToMinutes(draft.to) > timeToMinutes(draft.from);
  const hoursPerDay = timesValid ? (timeToMinutes(draft.to) - timeToMinutes(draft.from)) / 60 : 0;
  const freeHoursPerMonth = Math.round(hoursPerDay * draft.days.length * WEEKS_PER_MONTH);
  const monthlyEstimate = priceValue > 0 ? Math.round(priceValue * freeHoursPerMonth * ASSUMED_OCCUPANCY) : 0;
  const spotType = SPOT_TYPES.find((t) => t.key === draft.type) ?? SPOT_TYPES[0];
  const access = ACCESS_METHODS.find((a) => a.key === draft.access) ?? ACCESS_METHODS[0];

  const fullAddress = location
    ? (draft.district && !location.address.includes(draft.district) ? `${location.address}, ${draft.district}` : location.address)
    : '';
  const hasTwoDecimalsMax = /^\d+([.,]\d{1,2})?$/.test(String(draft.price).trim());
  const windowCount = timesValid && draft.days.length ? buildWindows(draft).length : 0;

  const errors = {};
  if (!location) errors.location = 'Wybierz adres z listy podpowiedzi.';
  else if (location.lat === 0 && location.lng === 0) errors.location = 'Miejsce musi być wskazane na mapie.';
  else if (fullAddress.length > LIMITS.address) errors.location = `Adres może mieć maksymalnie ${LIMITS.address} znaków.`;
  if (!(priceValue >= LIMITS.priceMin && priceValue <= LIMITS.priceMax) || !hasTwoDecimalsMax) {
    errors.price = 'Podaj stawkę od 0,01 do 1000 zł (maks. 2 miejsca po przecinku).';
  }
  if (!draft.days.length) errors.days = 'Zaznacz przynajmniej jeden dzień.';
  if (!timesValid) errors.hours = 'Godzina „Dostępne do” musi być późniejsza niż „Dostępne od”.';
  else if (draft.days.length && windowCount === 0) errors.hours = 'W wybranym okresie nie ma żadnego przyszłego terminu.';
  const showError = (field) => submitted && errors[field];

  // ----- handlers -----
  const toggleDay = (index) =>
    update({ days: draft.days.includes(index) ? draft.days.filter((d) => d !== index) : [...draft.days, index] });

  const back = () => navigate('/dashboard');
  const cancel = () => {
    clearDraft();
    back();
  };

  const pickPhoto = async (file) => {
    setPhotoError('');
    if (!file) return;
    if (!file.type.startsWith('image/')) { setPhotoError('Wybierz plik graficzny (JPG, PNG, WebP).'); return; }
    if (file.size > 15 * 1024 * 1024) { setPhotoError('Zdjęcie jest za duże (maks. 15 MB).'); return; }
    try {
      setPhoto(await compressImage(file));
    } catch {
      setPhotoError('Nie udało się wczytać zdjęcia.');
    }
  };

  const buildPayload = () => {
    const details = [
      draft.spotNumber.trim() && `Stanowisko: ${draft.spotNumber.trim()}`,
      `Wjazd: ${access.label}`,
      `Dostępność: ${formatDays(draft.days)}, ${draft.from}–${draft.to}`,
    ].filter(Boolean).join('\n');

    // The API only stores title/description/address/coords/price, so the extra
    // fields go into the description ("Udogodnienia:" drives filters and detail tiles).
    return {
      title: `${streetOf(location.address)} — ${spotType.short}`.slice(0, LIMITS.title),
      description: `${details}\n\nUdogodnienia: ${spotType.short}, ${access.tag}`.slice(0, LIMITS.description),
      address: fullAddress,
      latitude: location.lat,
      longitude: location.lng,
      pricePerHour: Math.round(priceValue * 100) / 100,
    };
  };

  const handleSubmit = async (e) => {
    e.preventDefault();
    setSubmitted(true);
    setSaveErrors([]);
    if (Object.keys(errors).length) {
      requestAnimationFrame(() =>
        document.querySelector('.field-error')?.scrollIntoView({ behavior: 'smooth', block: 'center' }));
      return;
    }

    setSaving(true);
    let spot;
    try {
      // The API has no image upload yet, so the photo is not sent to the server.
      spot = await parkingSpotService.create(buildPayload());
    } catch (err) {
      // 400 -> { error, errors[] } with Polish messages; 401/403 -> session or role problem.
      setSaveErrors(getApiError(err, 'Nie udało się zapisać miejsca.').messages);
      setSaving(false);
      return;
    }

    // A spot without availability windows cannot be booked: send one window per day.
    const windows = buildWindows(draft);
    setProgress({ done: 0, total: windows.length });
    const failed = await runLimited(
      windows.map((w) => () => availabilityService.add(spot.id, w.startDate, w.endDate)),
      WINDOW_CONCURRENCY,
      (done) => setProgress({ done, total: windows.length }),
    );

    clearDraft();
    navigate(`/parking-spots/${spot.id}`, {
      state: { justCreated: true, windowsAdded: windows.length - failed, windowsFailed: failed },
    });
  };

  const previewTitle = location ? `${streetOf(location.address)} — ${spotType.short}` : 'Twoje stanowisko';
  const previewAddress = location
    ? [location.address.split(',')[0], draft.district].filter(Boolean).join(' • ')
    : 'Wybierz adres, aby zobaczyć podgląd';

  return (
    <div className="add-spot">
      {/* Contextual header (task flow) */}
      <div className="task-header">
        <div className="task-header-inner">
          <div className="task-header-left">
            <button type="button" className="task-back" onClick={back}>
              <Icon name="arrowRight" size={16} className="flip" />
              Wróć do panelu
            </button>
            <span className="task-divider" aria-hidden="true" />
            <img src="/favicon.png" alt="" className="task-logo" width="32" height="32" />
            <span className="task-title">Dodaj miejsce parkingowe</span>
          </div>
          <span className="task-status"><Icon name="check" size={14} strokeWidth={2.4} /> Szkic zapisany automatycznie</span>
        </div>
      </div>

      <main className="add-spot-main">
        <div className="add-spot-intro">
          <h1>Wystaw swoje stanowisko na wynajem</h1>
          <p>Określ lokalizację, sposób otwierania bramy, stawkę godzinową oraz dni, w których miejsce stoi puste.</p>
        </div>

        <form className="sp-layout" onSubmit={handleSubmit} noValidate>
          <div className="sp-sections">
            {/* 1. Location & type */}
            <section className="sp-card">
              <StepHead number="1" title="Lokalizacja i typ miejsca" text="Gdzie znajduje się stanowisko i jak się do niego dostać." />

              <div className="sp-grid-8-4">
                <div>
                  <AddressSearch
                    variant="labeled"
                    label="Ulica i numer budynku w Krakowie"
                    placeholder="np. ul. Starowiślna 42"
                    selectedAddress={location?.address}
                    onSelect={(loc) => update({ location: loc })}
                  />
                  {showError('location') && <p className="field-error">{errors.location}</p>}
                </div>
                <label className="sp-field">
                  <span>Dzielnica</span>
                  <span className="sp-select">
                    <select value={draft.district} onChange={(e) => update({ district: e.target.value })}>
                      <option value="">Wybierz</option>
                      {DISTRICTS.map((d) => <option key={d} value={d}>{d}</option>)}
                    </select>
                    <Icon name="chevronDown" size={18} />
                  </span>
                </label>
              </div>

              <div className="sp-field">
                <span>Typ miejsca</span>
                <div className="sp-types" role="radiogroup" aria-label="Typ miejsca">
                  {SPOT_TYPES.map((t) => (
                    <label key={t.key} className={`sp-type${draft.type === t.key ? ' sp-type-active' : ''}`}>
                      <input
                        type="radio"
                        name="spot-type"
                        value={t.key}
                        checked={draft.type === t.key}
                        onChange={() => update({ type: t.key })}
                      />
                      <span className="sp-type-icon"><Icon name={t.icon} size={20} strokeWidth={2} /></span>
                      <strong>{t.title}</strong>
                      <small>{t.text}</small>
                      <span className="sp-type-check" aria-hidden="true"><Icon name="check" size={12} strokeWidth={3} /></span>
                    </label>
                  ))}
                </div>
              </div>

              <div className="sp-grid-2">
                <label className="sp-field">
                  <span>Numer stanowiska <em>(opcjonalnie)</em></span>
                  <input
                    type="text"
                    className="sp-mono"
                    value={draft.spotNumber}
                    maxLength={12}
                    onChange={(e) => update({ spotNumber: e.target.value.toUpperCase() })}
                    placeholder="B-08"
                  />
                </label>
                <label className="sp-field">
                  <span>Sposób otwierania wjazdu</span>
                  <span className="sp-select">
                    <select value={draft.access} onChange={(e) => update({ access: e.target.value })}>
                      {ACCESS_METHODS.map((a) => <option key={a.key} value={a.key}>{a.label}</option>)}
                    </select>
                    <Icon name="chevronDown" size={18} />
                  </span>
                </label>
              </div>
            </section>

            {/* 2. Price & availability */}
            <section className="sp-card">
              <StepHead number="2" title="Cena i harmonogram dostępności" text="Ile kosztuje godzina parkowania i kiedy miejsce stoi puste." />

              <div className="sp-price-row">
                <label className="sp-field sp-price-field">
                  <span>Stawka za godzinę (PLN)</span>
                  <span className="sp-suffix">
                    <input
                      type="text"
                      inputMode="decimal"
                      className="sp-mono"
                      value={draft.price}
                      onChange={(e) => update({ price: e.target.value.replace(/[^\d.,]/g, '') })}
                      aria-invalid={Boolean(showError('price'))}
                    />
                    <em>zł / h</em>
                  </span>
                </label>
                <div className="sp-presets" role="group" aria-label="Szybki wybór stawki">
                  {PRICE_PRESETS.map((p) => (
                    <button
                      type="button"
                      key={p}
                      className={`sp-preset${priceValue === p ? ' sp-preset-active' : ''}`}
                      onClick={() => update({ price: String(p) })}
                    >
                      {p} zł
                    </button>
                  ))}
                </div>
              </div>
              {showError('price') && <p className="field-error">{errors.price}</p>}

              <div className="sp-field">
                <span>Dni, gdy miejsce jest wolne</span>
                <div className="sp-days">
                  {DAYS.map((day, i) => {
                    const active = draft.days.includes(i);
                    return (
                      <button
                        type="button"
                        key={day}
                        className={`sp-day${active ? ' sp-day-active' : ''}`}
                        aria-pressed={active}
                        onClick={() => toggleDay(i)}
                      >
                        {day}
                      </button>
                    );
                  })}
                </div>
                {showError('days') && <p className="field-error">{errors.days}</p>}
              </div>

              <div className="sp-grid-2">
                <label className="sp-field">
                  <span>Dostępne od</span>
                  <input type="time" value={draft.from} onChange={(e) => update({ from: e.target.value })} />
                </label>
                <label className="sp-field">
                  <span>Dostępne do</span>
                  <input type="time" value={draft.to} onChange={(e) => update({ to: e.target.value })} />
                </label>
              </div>
              {showError('hours') && <p className="field-error">{errors.hours}</p>}

              <div className="sp-grid-2">
                <label className="sp-field">
                  <span>Publikuj terminy na</span>
                  <span className="sp-select">
                    <select value={draft.weeks} onChange={(e) => update({ weeks: Number(e.target.value) })}>
                      {PUBLISH_PERIODS.map((p) => <option key={p.weeks} value={p.weeks}>{p.label}</option>)}
                    </select>
                    <Icon name="chevronDown" size={18} />
                  </span>
                </label>
                <p className="sp-hint">
                  <Icon name="info" size={16} />
                  <span>
                    Kierowcy mogą rezerwować tylko w tych terminach ({windowCount}{' '}
                    {windowCount === 1 ? 'termin' : 'terminów'}). Kolejne dodasz w panelu właściciela.
                    Ustaw 00:00–23:59, aby udostępnić całą dobę.
                  </span>
                </p>
              </div>
            </section>
          </div>

          {/* Summary / publish */}
          <aside className="sp-aside">
            <div className="sp-card sp-summary">
              <button
                type="button"
                className={`sp-photo${photo ? ' sp-photo-filled' : ''}`}
                onClick={() => fileRef.current?.click()}
                aria-label={photo ? 'Zmień zdjęcie stanowiska' : 'Dodaj zdjęcie stanowiska'}
              >
                {photo ? (
                  <>
                    <img src={photo} alt="Podgląd zdjęcia stanowiska" />
                    <span className="sp-photo-change"><Icon name="camera" size={16} /> Zmień zdjęcie</span>
                  </>
                ) : (
                  <span className="sp-photo-empty">
                    <span className="sp-photo-icon"><Icon name="camera" size={24} /></span>
                    <strong>Dodaj zdjęcie stanowiska</strong>
                    <small>Opcjonalnie · JPG, PNG lub WebP</small>
                  </span>
                )}
              </button>
              <input
                ref={fileRef}
                type="file"
                accept="image/*"
                hidden
                onChange={(e) => { pickPhoto(e.target.files?.[0]); e.target.value = ''; }}
              />
              {(photo || photoError) && (
                <div className="sp-photo-meta">
                  <span className={photoError ? 'sp-photo-error' : ''}>
                    {photoError || 'Tylko podgląd — serwer nie zapisuje jeszcze zdjęć'}
                  </span>
                  {photo && <button type="button" onClick={() => setPhoto(null)}>Usuń</button>}
                </div>
              )}

              <div className="sp-preview">
                <span className="sp-label">Podgląd ogłoszenia</span>
                <h3 className={location ? '' : 'sp-muted'}>{previewTitle}</h3>
                <p>{previewAddress}</p>
                <div className="sp-tags">
                  <span>{spotType.title}</span>
                  <span>{access.tag}</span>
                  {draft.spotNumber.trim() && <span className="sp-mono">#{draft.spotNumber.trim()}</span>}
                </div>
                <dl className="sp-facts">
                  <div><dt><Icon name="calendar" size={16} /> Dostępność</dt><dd>{formatDays(draft.days)}</dd></div>
                  <div><dt><Icon name="clock" size={16} /> Godziny</dt><dd>{timesValid ? `${draft.from}–${draft.to}` : '—'}</dd></div>
                  <div><dt><Icon name="calendar" size={16} /> Terminy do rezerwacji</dt><dd>{windowCount}</dd></div>
                  <div><dt><Icon name="wallet" size={16} /> Stawka</dt><dd className="sp-mono">{priceValue > 0 ? `${formatMoney(priceValue)} / h` : '—'}</dd></div>
                </dl>
              </div>

              <div className="sp-estimate">
                <span>Szacowany przychód miesięczny</span>
                <strong>~ {formatMoney(monthlyEstimate)}</strong>
                <small>przy ok. {Math.round(ASSUMED_OCCUPANCY * 100)}% obłożenia z {freeHoursPerMonth} wolnych godzin</small>
              </div>

              {saveErrors.length > 0 && (
                <div className="alert alert-error sp-errors" role="alert">
                  <strong>Nie udało się opublikować miejsca:</strong>
                  <ul>{saveErrors.map((m) => <li key={m}>{m}</li>)}</ul>
                </div>
              )}

              <div className="sp-actions">
                <button type="submit" className="sp-btn sp-btn-primary" disabled={saving}>
                  <Icon name="upload" size={18} strokeWidth={2.2} />
                  {!saving ? 'Opublikuj stanowisko'
                    : progress ? `Dodawanie terminów ${progress.done}/${progress.total}…` : 'Publikowanie…'}
                </button>
                <button type="button" className="sp-btn sp-btn-secondary" onClick={cancel}>Anuluj</button>
              </div>
              <p className="sp-footnote">
                Publikując, akceptujesz <Link to="/regulamin">Regulamin</Link>.
              </p>
            </div>
          </aside>
        </form>
      </main>
    </div>
  );
}
