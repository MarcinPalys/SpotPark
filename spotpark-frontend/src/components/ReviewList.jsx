import Avatar from './Avatar';
import { StarRating } from './Stars';
import '../styles/reviews.css';

/** Reviews with the author's photo, stars, date and comment. */
export default function ReviewList({ reviews, emptyText = 'Brak opinii.', limit }) {
  if (!reviews.length) return <p className="review-empty">{emptyText}</p>;
  const shown = limit ? reviews.slice(0, limit) : reviews;
  return (
    <ul className="review-list">
      {shown.map((r) => (
        <li key={r.id} className="review">
          <Avatar userId={r.authorId} name={r.authorName} size={40} />
          <div className="review-body">
            <div className="review-head">
              <strong>{r.authorName || 'Użytkownik SpotPark'}</strong>
              <StarRating value={r.rating} size={14} />
              <span className="review-date">
                {new Date(r.createdAt).toLocaleDateString('pl-PL', { day: 'numeric', month: 'long', year: 'numeric' })}
              </span>
            </div>
            {r.comment && <p>{r.comment}</p>}
          </div>
        </li>
      ))}
    </ul>
  );
}
