import { useAvatar } from '../hooks/useLocalData';
import '../styles/reviews.css';

/** Profile photo of a user, or their initials on a coloured circle. */
export default function Avatar({ userId, name, size = 40, className = '' }) {
  const src = useAvatar(userId);
  const initials = (name ?? '')
    .split(/\s+/)
    .filter(Boolean)
    .slice(0, 2)
    .map((part) => part[0].toUpperCase())
    .join('') || '?';

  return (
    <span
      className={`avatar ${className}`}
      style={{ width: size, height: size, fontSize: Math.round(size * 0.4) }}
      aria-hidden="true"
    >
      {src ? <img src={src} alt="" /> : initials}
    </span>
  );
}
