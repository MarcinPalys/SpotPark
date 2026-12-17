import { useCallback, useEffect, useState } from 'react';
import { availabilityService } from '../services/availabilityService';
import { getApiError } from '../utils/apiError';
import { formatRange, isTime, timeToMinutes, toDateInput, toUtcIso } from '../utils/time';
import Icon from './Icon';

const DAYS_AHEAD = 90;

/**
 * Owner's availability windows of one spot: list (next 90 days), add, delete.
 * Calls onChange() after every successful change (e.g. to refresh statistics).
 */
export default function AvailabilityManager({ spotId, onChange }) {
  const [windows, setWindows] = useState(null);
  const [errors, setErrors] = useState([]);
  const [form, setForm] = useState(() => ({ date: toDateInput(), from: '08:00', to: '18:00' }));
  const [saving, setSaving] = useState(false);
  const [rowError, setRowError] = useState({});

  const load = useCallback(() => {
    const from = new Date();
    const to = new Date(from.getTime() + DAYS_AHEAD * 24 * 3600 * 1000);
    availabilityService.list(spotId, from.toISOString(), to.toISOString())
      .then((list) => {
        setWindows([...list].sort((a, b) => new Date(a.startDate) - new Date(b.startDate)));
        setErrors([]);
      })
      .catch((err) => setErrors(getApiError(err, 'Nie udało się pobrać terminów.').messages));
  }, [spotId]);

  useEffect(load, [load]);

  const wholeDay = form.from === '00:00' && form.to === '23:59';
  const formValid = isTime(form.from) && isTime(form.to) && timeToMinutes(form.to) > timeToMinutes(form.from);

  const add = async (e) => {
    e.preventDefault();
    if (!formValid) {
      setErrors(['Godzina „do” musi być późniejsza niż „od”.']);
      return;
    }
    setSaving(true);
    setErrors([]);
    try {
      const start = toUtcIso(form.date, form.from);
      const end = wholeDay
        ? new Date(new Date(`${form.date}T00:00`).getTime() + 24 * 3600 * 1000).toISOString()
        : toUtcIso(form.date, form.to);
      await availabilityService.add(spotId, start, end);
      load();
      onChange?.();
    } catch (err) {
      setErrors(getApiError(err, 'Nie udało się dodać terminu.').messages);
    } finally {
      setSaving(false);
    }
  };

  const remove = async (w) => {
    setRowError((r) => ({ ...r, [w.id]: null }));
    try {
      await availabilityService.remove(spotId, w.id);
      setWindows((list) => list.filter((x) => x.id !== w.id));
      onChange?.();
    } catch (err) {
      setRowError((r) => ({ ...r, [w.id]: getApiError(err, 'Nie udało się usunąć terminu.').messages.join(' ') }));
    }
  };

  return (
    <div className="avail">
      <div className="avail-head">
        <h4>Terminy dostępności <span>najbliższe {DAYS_AHEAD} dni</span></h4>
        <p>Kierowcy mogą rezerwować tylko w tych przedziałach. Rezerwacja musi się zmieścić w całości w jednym terminie.</p>
      </div>

      <form className="avail-form" onSubmit={add}>
        <label><span>Dzień</span>
          <input type="date" value={form.date} min={toDateInput()} onChange={(e) => e.target.value && setForm((f) => ({ ...f, date: e.target.value }))} />
        </label>
        <label><span>Od</span>
          <input type="time" value={form.from} onChange={(e) => setForm((f) => ({ ...f, from: e.target.value }))} />
        </label>
        <label><span>Do</span>
          <input type="time" value={form.to} onChange={(e) => setForm((f) => ({ ...f, to: e.target.value }))} />
        </label>
        <button type="submit" className="btn btn-primary btn-sm" disabled={saving}>
          <Icon name="plus" size={16} /> {saving ? 'Dodawanie…' : 'Dodaj termin'}
        </button>
      </form>
      <p className="avail-hint">Ustaw 00:00–23:59, aby udostępnić całą dobę.</p>
      {errors.length > 0 && <div className="alert alert-error">{errors.join(' ')}</div>}

      {windows === null ? (
        <div className="spinner-wrapper"><div className="spinner" /></div>
      ) : windows.length === 0 ? (
        <p className="dash-muted">Brak terminów — to miejsce nie przyjmie teraz żadnej rezerwacji.</p>
      ) : (
        <ul className="avail-list">
          {windows.map((w) => (
            <li key={w.id}>
              <span><Icon name="clock" size={15} /> {formatRange(w.startDate, w.endDate)}</span>
              <button type="button" className="btn btn-ghost btn-sm dash-danger-text" onClick={() => remove(w)} aria-label="Usuń termin">
                <Icon name="close" size={16} />
              </button>
              {rowError[w.id] && <p className="dash-row-error">{rowError[w.id]}</p>}
            </li>
          ))}
        </ul>
      )}
    </div>
  );
}
