import { useEffect, useState } from 'react';
import { parkingSpotService } from '../services/parkingSpotService';
import { reviewService } from '../services/reviewService';
import { LocalStorageFullError } from '../services/localStore';
import { useAuth } from '../hooks/useAuth';
import { StarInput } from './Stars';
import Icon from './Icon';
import '../styles/reviews.css';

const COMMENT_MAX = 500;

/**
 * Driver rates a finished/paid reservation: the parking spot and its host (owner).
 * `existing` = { spot, host } reviews already given for this reservation (to edit them).
 */
export default function ReviewForm({ reservation, existing, onDone }) {
  const { user } = useAuth();
  const [ownerId, setOwnerId] = useState(null);
  const [spotRating, setSpotRating] = useState(existing?.spot?.rating ?? 0);
  const [comment, setComment] = useState(existing?.spot?.comment ?? '');
  const [hostRating, setHostRating] = useState(existing?.host?.rating ?? 0);
  const [hostComment, setHostComment] = useState(existing?.host?.comment ?? '');
  const [error, setError] = useState('');

  // The host is the spot's owner (ReservationResponse has no owner id).
  useEffect(() => {
    parkingSpotService.getById(reservation.parkingSpotId)
      .then((spot) => setOwnerId(spot.ownerId))
      .catch(() => setOwnerId(null));
  }, [reservation.parkingSpotId]);

  const submit = (e) => {
    e.preventDefault();
    if (!spotRating) {
      setError('Wybierz ocenę miejsca (1–5 gwiazdek).');
      return;
    }
    const author = { authorId: user.id, authorName: user.firstName || user.email || 'Kierowca', reservationId: reservation.id };
    try {
      reviewService.addSpotReview({ ...author, spotId: reservation.parkingSpotId, rating: spotRating, comment: comment.trim() });
      if (hostRating && ownerId) {
        reviewService.addUserReview({ ...author, targetUserId: ownerId, role: 'host', rating: hostRating, comment: hostComment.trim() });
      }
      onDone?.();
    } catch (err) {
      setError(err instanceof LocalStorageFullError
        ? 'Pamięć przeglądarki jest pełna — nie udało się zapisać opinii.'
        : 'Nie udało się zapisać opinii.');
    }
  };

  return (
    <form className="review-form" onSubmit={submit}>
      <div className="review-form-part">
        <StarInput label="Jak oceniasz miejsce parkingowe?" value={spotRating} onChange={setSpotRating} />
        <textarea
          rows={2}
          maxLength={COMMENT_MAX}
          value={comment}
          onChange={(e) => setComment(e.target.value)}
          placeholder="Np. łatwy wjazd, dużo miejsca, dobrze oznaczone stanowisko…"
        />
      </div>
      <div className="review-form-part">
        <StarInput label="Jak oceniasz gospodarza?" value={hostRating} onChange={setHostRating} />
        <textarea
          rows={2}
          maxLength={COMMENT_MAX}
          value={hostComment}
          onChange={(e) => setHostComment(e.target.value)}
          placeholder="Np. szybki kontakt, jasne instrukcje dojazdu… (opcjonalnie)"
          disabled={!ownerId}
        />
      </div>
      {error && <p className="dash-row-error">{error}</p>}
      <div className="review-form-actions">
        <button type="submit" className="btn btn-primary btn-sm"><Icon name="star" size={16} /> {existing?.spot ? 'Zapisz zmiany' : 'Wystaw opinię'}</button>
        <button type="button" className="btn btn-outline btn-sm" onClick={onDone}>Anuluj</button>
        <span className="review-form-note">Opinie są na razie zapisywane tylko w tej przeglądarce.</span>
      </div>
    </form>
  );
}
