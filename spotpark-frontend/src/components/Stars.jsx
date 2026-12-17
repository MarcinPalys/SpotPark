import { useState } from 'react';
import Icon from './Icon';
import '../styles/reviews.css';

const LABELS = ['', 'Słabo', 'Może być', 'Dobrze', 'Bardzo dobrze', 'Świetnie'];

/** Read-only 1–5 stars (rounded to whole stars). */
export function StarRating({ value, size = 16 }) {
  const full = Math.round(value ?? 0);
  return (
    <span className="stars" aria-label={`Ocena ${value ?? 0} na 5`}>
      {[1, 2, 3, 4, 5].map((n) => (
        <Icon key={n} name="star" size={size} filled={n <= full} className={n <= full ? 'star-on' : 'star-off'} />
      ))}
    </span>
  );
}

/** Clickable 1–5 stars with a hover preview and a text label. */
export function StarInput({ value, onChange, size = 26, label }) {
  const [hover, setHover] = useState(0);
  const shown = hover || value;
  return (
    <div className="star-input">
      {label && <span className="star-input-label">{label}</span>}
      <div className="star-input-row" role="radiogroup" aria-label={label ?? 'Ocena'} onMouseLeave={() => setHover(0)}>
        {[1, 2, 3, 4, 5].map((n) => (
          <button
            key={n}
            type="button"
            role="radio"
            aria-checked={value === n}
            aria-label={`${n} na 5`}
            className="star-btn"
            onMouseEnter={() => setHover(n)}
            onClick={() => onChange(n)}
          >
            <Icon name="star" size={size} filled={n <= shown} className={n <= shown ? 'star-on' : 'star-off'} />
          </button>
        ))}
        <span className="star-input-text">{LABELS[shown] ?? ''}</span>
      </div>
    </div>
  );
}
