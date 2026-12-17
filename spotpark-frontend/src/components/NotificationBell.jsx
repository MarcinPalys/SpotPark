import { useEffect, useRef, useState, useSyncExternalStore } from 'react';
import { useNavigate } from 'react-router-dom';
import { notificationService } from '../services/notificationService';
import { relativeTime } from '../utils/time';
import Icon from './Icon';
import '../styles/notifications.css';

const REFRESH_MS = 60 * 1000;
const TOAST_MS = 6000;

const TYPE_ICON = {
  booking: { icon: 'car', tone: 'green' },
  paid: { icon: 'check', tone: 'green' },
  payment: { icon: 'card', tone: 'amber' },
  soon: { icon: 'clock', tone: 'blue' },
  cancelled: { icon: 'close', tone: 'red' },
  review: { icon: 'star', tone: 'amber' },
};

/** Bell with unread badge, dropdown list and toasts for new notifications (checked every minute). */
export default function NotificationBell({ userId, isOwner }) {
  const navigate = useNavigate();
  const all = useSyncExternalStore(notificationService.subscribe, notificationService.getAll);
  const items = all[userId]?.items ?? [];
  const unread = items.filter((n) => !n.read).length;

  const [open, setOpen] = useState(false);
  const [toasts, setToasts] = useState([]);
  const rootRef = useRef(null);

  // Check for changes now, every minute and when the tab becomes visible again.
  useEffect(() => {
    if (!userId) return undefined;
    let cancelled = false;
    const run = () => {
      notificationService.refresh({ userId, isOwner })
        .then((added) => {
          if (cancelled || !added.length) return;
          setToasts((t) => [...added.slice(0, 3), ...t].slice(0, 3));
        })
        .catch(() => { /* backend offline — try again next time */ });
    };
    run();
    const timer = setInterval(run, REFRESH_MS);
    const onVisible = () => { if (document.visibilityState === 'visible') run(); };
    document.addEventListener('visibilitychange', onVisible);
    return () => {
      cancelled = true;
      clearInterval(timer);
      document.removeEventListener('visibilitychange', onVisible);
    };
  }, [userId, isOwner]);

  // Toasts disappear after a few seconds.
  useEffect(() => {
    if (!toasts.length) return undefined;
    const timer = setTimeout(() => setToasts((t) => t.slice(0, -1)), TOAST_MS);
    return () => clearTimeout(timer);
  }, [toasts]);

  // Close the dropdown on an outside click or Escape.
  useEffect(() => {
    if (!open) return undefined;
    const onClick = (e) => { if (!rootRef.current?.contains(e.target)) setOpen(false); };
    const onKey = (e) => { if (e.key === 'Escape') setOpen(false); };
    document.addEventListener('mousedown', onClick);
    document.addEventListener('keydown', onKey);
    return () => {
      document.removeEventListener('mousedown', onClick);
      document.removeEventListener('keydown', onKey);
    };
  }, [open]);

  const openItem = (n) => {
    notificationService.markRead(userId, n.id);
    setOpen(false);
    setToasts((t) => t.filter((x) => x.id !== n.id));
    if (n.link) navigate(n.link);
  };

  return (
    <div className="notif" ref={rootRef}>
      <button
        type="button"
        className={`notif-bell${open ? ' notif-bell-open' : ''}`}
        onClick={() => setOpen((o) => !o)}
        aria-label={unread ? `Powiadomienia (${unread} nieprzeczytanych)` : 'Powiadomienia'}
        aria-expanded={open}
      >
        <Icon name="bell" size={22} />
        {unread > 0 && <span className="notif-count">{unread > 9 ? '9+' : unread}</span>}
      </button>

      {open && (
        <div className="notif-panel" role="dialog" aria-label="Powiadomienia">
          <div className="notif-head">
            <strong>Powiadomienia</strong>
            {unread > 0 && (
              <button type="button" onClick={() => notificationService.markAllRead(userId)}>Oznacz wszystkie jako przeczytane</button>
            )}
          </div>
          {items.length === 0 ? (
            <div className="notif-empty">
              <span><Icon name="bell" size={26} /></span>
              <p>Nie masz jeszcze powiadomień.</p>
              <small>Tu zobaczysz nowe rezerwacje, płatności i opinie.</small>
            </div>
          ) : (
            <ul className="notif-list">
              {items.map((n) => <NotificationItem key={n.id} n={n} onOpen={openItem} />)}
            </ul>
          )}
          <div className="notif-foot">Sprawdzamy nowości co minutę, gdy strona jest otwarta.</div>
        </div>
      )}

      {toasts.length > 0 && (
        <div className="notif-toasts" aria-live="polite">
          {toasts.map((n) => (
            <div key={n.id} className="notif-toast">
              <NotificationItem n={n} onOpen={openItem} compact />
              <button type="button" className="notif-toast-close" aria-label="Zamknij" onClick={() => setToasts((t) => t.filter((x) => x.id !== n.id))}>
                <Icon name="close" size={14} />
              </button>
            </div>
          ))}
        </div>
      )}
    </div>
  );
}

function NotificationItem({ n, onOpen, compact = false }) {
  const meta = TYPE_ICON[n.type] ?? { icon: 'bell', tone: 'blue' };
  const Tag = compact ? 'div' : 'li';
  return (
    <Tag className={`notif-item${n.read ? '' : ' notif-unread'}`}>
      <button type="button" onClick={() => onOpen(n)}>
        <span className={`notif-icon notif-${meta.tone}`}><Icon name={meta.icon} size={18} strokeWidth={2} /></span>
        <span className="notif-text">
          <strong>{n.title}</strong>
          <span>{n.body}</span>
          <em>{relativeTime(n.createdAt)}</em>
        </span>
        {!n.read && !compact && <span className="notif-dot" aria-label="Nieprzeczytane" />}
      </button>
    </Tag>
  );
}
