// The API has no "spot type" field yet, so categories are recognised from the title and
// description (the add-spot form appends "Udogodnienia: Garaż, Ładowarka EV, …" to it).
export const SPOT_FILTERS = [
  { key: 'all', label: 'Wszystkie' },
  { key: 'garage', label: 'Garaż podziemny', type: 'Garaż', pattern: /gara[żz]|podziemn/i },
  { key: 'courtyard', label: 'Podwórze / Pod blokiem', type: 'Podwórze / pod blokiem', pattern: /podw[óo]rz|pod blok|osiedl/i },
  { key: 'ev', label: 'Ładowarka EV', type: 'Z ładowarką EV', pattern: /\bev\b|[łl]adowark|wallbox/i },
];

export function matchesFilter(spot, key) {
  const filter = SPOT_FILTERS.find((f) => f.key === key);
  if (!filter?.pattern) return true;
  return filter.pattern.test(`${spot.title ?? ''} ${spot.description ?? ''}`);
}

/** Amenities listed by the host ("Udogodnienia: …" line of the description). */
export function spotAmenities(spot) {
  const match = /Udogodnienia:\s*(.+)$/m.exec(spot.description ?? '');
  return match ? match[1].split(',').map((s) => s.trim()).filter(Boolean) : [];
}
