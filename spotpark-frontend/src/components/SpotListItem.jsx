import { Link, useNavigate } from 'react-router-dom';
import Icon from './Icon';
import { spotAmenities } from '../utils/spotCategories';
import { useSpotReviews } from '../hooks/useLocalData';

/**
 * Offer card in the list next to the map.
 * Clicking it opens the spot page (details + booking) with the chosen date/hours (`reserveQuery`);
 * hovering highlights the spot's pin on the map (`onHover`).
 */
export default function SpotListItem({ spot, distanceText, selected, onHover, reserveQuery = '' }) {
  const navigate = useNavigate();
  const photo = spot.imageUrls?.[0];
  const feature = spotAmenities(spot)[0];
  const reviews = useSpotReviews(spot.id);
  const href = `/parking-spots/${spot.id}${reserveQuery}`;

  return (
    <article
      id={`spot-${spot.id}`}
      className={`spot-card${selected ? ' spot-card-selected' : ''}`}
      onClick={() => navigate(href)}
      onKeyDown={(e) => { if (e.key === 'Enter' && e.target === e.currentTarget) navigate(href); }}
      onMouseEnter={() => onHover?.(spot.id)}
      onMouseLeave={() => onHover?.(null)}
      tabIndex={0}
      role="link"
      aria-label={`${spot.title} – zobacz szczegóły i zarezerwuj`}
    >
      <div className="spot-card-photo">
        {photo ? (
          <img src={photo} alt="" loading="lazy" />
        ) : (
          <Icon name="parking" size={36} strokeWidth={1.5} />
        )}
      </div>

      <div className="spot-card-body">
        <div className="spot-card-top">
          <div className="spot-card-heading">
            <h2>{spot.title}</h2>
            <p>
              {spot.address}
              {distanceText && <> • {distanceText}</>}
              {reviews.count > 0 && <span className="spot-card-rating"> • ★ {reviews.average.toFixed(1).replace('.', ',')} ({reviews.count})</span>}
            </p>
          </div>
          <span className="spot-card-price">{Number(spot.pricePerHour).toLocaleString('pl-PL')} zł/h</span>
        </div>

        <div className="spot-card-bottom">
          <div className="spot-card-tags">
            <span className={`status-badge${spot.isAvailable ? '' : ' status-badge-off'}`}>
              {spot.isAvailable ? 'Dostępne' : 'Zajęte'}
            </span>
            {feature && <span className="spot-card-feature">{feature}</span>}
          </div>
          <Link to={href} className="spot-card-link" onClick={(e) => e.stopPropagation()} tabIndex={-1}>
            Rezerwuj
          </Link>
        </div>
      </div>
    </article>
  );
}
