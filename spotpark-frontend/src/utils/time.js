const pad = (n) => String(n).padStart(2, '0');

/** Local date as YYYY-MM-DD (what <input type="date"> uses). */
export function toDateInput(date = new Date()) {
  return `${date.getFullYear()}-${pad(date.getMonth() + 1)}-${pad(date.getDate())}`;
}

/** Half-hour slots: "00:00" … "23:30". */
export const TIME_SLOTS = Array.from({ length: 48 }, (_, i) => `${pad(Math.floor(i / 2))}:${i % 2 ? '30' : '00'}`);

/** True for a complete "HH:MM" value (what <input type="time"> gives once filled in). */
export const isTime = (t) => /^([01]\d|2[0-3]):[0-5]\d$/.test(t ?? '');

export const timeToMinutes = (t) => {
  const [h, m] = t.split(':').map(Number);
  return h * 60 + m;
};
export const minutesToTime = (min) => `${pad(Math.floor(min / 60))}:${pad(min % 60)}`;

/** Next full hour today (capped so a 2-hour window still fits), plus a 2-hour end. */
export function defaultTimeWindow(now = new Date()) {
  const startMin = Math.min((now.getHours() + 1) * 60, 21 * 60);
  return { start: minutesToTime(startMin), end: minutesToTime(startMin + 120) };
}

export function hoursBetween(start, end) {
  return Math.max(0, (timeToMinutes(end) - timeToMinutes(start)) / 60);
}

/**
 * Local date + time -> ISO string in UTC ("…Z"). The backend treats a value without a zone as UTC,
 * so dates must always be sent through this.
 */
export function toUtcIso(dateStr, time) {
  return new Date(`${dateStr}T${time}`).toISOString();
}

/** UTC ISO from the API -> "20 grudnia, 14:00" (local time). */
export function formatDateTime(iso, { withYear = false, withWeekday = false } = {}) {
  return new Date(iso).toLocaleString('pl-PL', {
    weekday: withWeekday ? 'short' : undefined,
    day: 'numeric',
    month: 'long',
    year: withYear ? 'numeric' : undefined,
    hour: '2-digit',
    minute: '2-digit',
  });
}

/** UTC ISO -> "14:00" (local time). */
export function formatTime(iso) {
  return new Date(iso).toLocaleTimeString('pl-PL', { hour: '2-digit', minute: '2-digit' });
}

/** Date -> local "YYYY-MM-DD" and "HH:MM" parts (for filling form fields from API dates). */
export function toLocalParts(date) {
  const d = new Date(date);
  return { date: toDateInput(d), time: `${pad(d.getHours())}:${pad(d.getMinutes())}` };
}

/** "pt., 19 grudnia, 08:00–18:00", or "… → …" when the period spans several days. */
export function formatRange(startIso, endIso) {
  if (toDateInput(new Date(startIso)) === toDateInput(new Date(endIso))) {
    return `${formatDateTime(startIso, { withWeekday: true })}–${formatTime(endIso)}`;
  }
  return `${formatDateTime(startIso, { withWeekday: true })} → ${formatDateTime(endIso, { withWeekday: true })}`;
}

/** "przed chwilą", "5 min temu", "3 godz. temu", "wczoraj", "17 grudnia". */
export function relativeTime(isoDate) {
  const diff = Date.now() - new Date(isoDate).getTime();
  const min = Math.floor(diff / 60000);
  if (min < 1) return 'przed chwilą';
  if (min < 60) return `${min} min temu`;
  const hours = Math.floor(min / 60);
  if (hours < 24) return `${hours} godz. temu`;
  if (hours < 48) return 'wczoraj';
  return new Date(isoDate).toLocaleDateString('pl-PL', { day: 'numeric', month: 'long' });
}

/** "Grudzień 2026" for the current month. */
export function currentMonthLabel() {
  const label = new Date().toLocaleDateString('pl-PL', { month: 'long', year: 'numeric' });
  return label.charAt(0).toUpperCase() + label.slice(1);
}

/** "Dziś" / "Jutro" / "03.12" for a date (ms or ISO). */
export function shortDayLabel(value) {
  const day = toDateInput(new Date(value));
  if (day === toDateInput()) return 'Dziś';
  if (day === toDateInput(new Date(Date.now() + 86400000))) return 'Jutro';
  const d = new Date(value);
  return `${pad(d.getDate())}.${pad(d.getMonth() + 1)}`;
}

/** True when the local date + time ("YYYY-MM-DD", "HH:MM") is already in the past. */
export function isInPast(dateStr, time) {
  return new Date(`${dateStr}T${time}`) < new Date();
}

/** "dziś" / "jutro" / "20 listopada" — for use inside sentences ("… na dziś"). */
export function relativeDayText(dateStr) {
  if (dateStr === toDateInput()) return 'dziś';
  if (dateStr === toDateInput(new Date(Date.now() + 86400000))) return 'jutro';
  return formatDayLabel(dateStr);
}

/** "20 listopada" style label for a YYYY-MM-DD string. */
export function formatDayLabel(dateStr) {
  const today = toDateInput();
  const tomorrow = toDateInput(new Date(Date.now() + 86400000));
  if (dateStr === today) return 'Dzisiaj';
  if (dateStr === tomorrow) return 'Jutro';
  const [y, m, d] = dateStr.split('-').map(Number);
  return new Date(y, m - 1, d).toLocaleDateString('pl-PL', { day: 'numeric', month: 'long' });
}
