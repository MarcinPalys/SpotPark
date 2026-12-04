import { MapContainer, TileLayer, Marker } from 'react-leaflet';
import 'leaflet/dist/leaflet.css';
import { TILE_URL, TILE_ATTRIBUTION, selectedIcon } from './mapConfig';

/** Small static map with a single pin (spot detail page). */
export default function SpotLocationMap({ lat, lng, zoom = 16, className = '' }) {
  return (
    <MapContainer
      center={[lat, lng]}
      zoom={zoom}
      scrollWheelZoom={false}
      dragging={false}
      doubleClickZoom={false}
      touchZoom={false}
      boxZoom={false}
      keyboard={false}
      zoomControl={false}
      className={`spot-location-map ${className}`}
    >
      <TileLayer attribution={TILE_ATTRIBUTION} url={TILE_URL} maxZoom={19} />
      <Marker position={[lat, lng]} icon={selectedIcon} interactive={false} />
    </MapContainer>
  );
}
