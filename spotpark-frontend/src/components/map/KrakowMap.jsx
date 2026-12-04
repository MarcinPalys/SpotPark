import { useEffect, useMemo, useRef } from 'react';
import { MapContainer, TileLayer, Marker, useMap } from 'react-leaflet';
import L from 'leaflet';
import 'leaflet/dist/leaflet.css';
import { KRAKOW_CENTER, hasCoordinates } from '../../utils/geo';
import { useReversePick } from '../../hooks/useReversePick';
import Icon from '../Icon';
import { MAX_BOUNDS, TILE_URL, TILE_ATTRIBUTION, selectedIcon } from './mapConfig';
import { MapClickHandler, FlyTo } from './MapParts';

/**
 * OpenStreetMap of Kraków.
 * - clicking the map reverse-geocodes the point and calls onPick({ address, lat, lng })
 * - spots are shown as price pins; clicking one calls onSpotSelect(id)
 * - activeId highlights a pin and pans to it when it is off-screen
 */
export default function KrakowMap({ spots, selected, onPick, activeId = null, onSpotSelect }) {
  const pick = useReversePick(onPick);
  const activeSpot = spots.find((s) => s.id === activeId && hasCoordinates(s));

  return (
    <MapContainer
      center={[KRAKOW_CENTER.lat, KRAKOW_CENTER.lng]}
      zoom={13}
      minZoom={11}
      maxBounds={MAX_BOUNDS}
      maxBoundsViscosity={0.8}
      zoomControl={false}
      className="krakow-map"
    >
      <TileLayer attribution={TILE_ATTRIBUTION} url={TILE_URL} maxZoom={19} />
      <MapControls />

      <MapClickHandler onClick={pick} />
      <FlyTo point={selected} minZoom={15} />
      <PanIntoView point={activeSpot ? { lat: activeSpot.latitude, lng: activeSpot.longitude } : null} />

      {spots.filter(hasCoordinates).map((spot) => (
        <SpotMarker
          key={spot.id}
          spot={spot}
          active={spot.id === activeId}
          onSelect={onSpotSelect}
        />
      ))}

      {selected && (
        <Marker
          position={[selected.lat, selected.lng]}
          icon={selectedIcon}
          zIndexOffset={1000}
          interactive={false}
        />
      )}
    </MapContainer>
  );
}

/** Zoom in / zoom out / re-centre buttons (top-right). */
function MapControls() {
  const map = useMap();
  const ref = useRef(null);

  // Clicks on the buttons must not reach the map (that would pick a location).
  useEffect(() => {
    if (!ref.current) return;
    L.DomEvent.disableClickPropagation(ref.current);
    L.DomEvent.disableScrollPropagation(ref.current);
  }, []);

  return (
    <div ref={ref} className="map-controls">
      <button type="button" onClick={() => map.zoomIn()} aria-label="Przybliż mapę">
        <Icon name="plus" size={20} />
      </button>
      <button type="button" onClick={() => map.zoomOut()} aria-label="Oddal mapę">
        <Icon name="minus" size={20} />
      </button>
      <button
        type="button"
        onClick={() => map.flyTo([KRAKOW_CENTER.lat, KRAKOW_CENTER.lng], 13, { duration: 0.6 })}
        aria-label="Wyśrodkuj na Krakowie"
      >
        <Icon name="locate" size={20} />
      </button>
    </div>
  );
}

/** Pans to the point only if it is outside the visible area. */
function PanIntoView({ point }) {
  const map = useMap();
  const lat = point?.lat;
  const lng = point?.lng;

  useEffect(() => {
    if (lat == null || lng == null) return;
    if (!map.getBounds().pad(-0.1).contains([lat, lng])) map.panTo([lat, lng], { duration: 0.5 });
  }, [map, lat, lng]);
  return null;
}

function SpotMarker({ spot, active, onSelect }) {
  const icon = useMemo(() => {
    const classes = ['price-pin', active && 'price-pin-active', !spot.isAvailable && 'price-pin-off']
      .filter(Boolean).join(' ');
    return L.divIcon({
      className: 'leaflet-div-reset',
      html: `<div class="${classes}">${Number(spot.pricePerHour)} zł/h</div>`,
      iconSize: [0, 0],
    });
  }, [spot.pricePerHour, spot.isAvailable, active]);

  const handlers = useMemo(() => ({ click: () => onSelect?.(spot.id) }), [onSelect, spot.id]);

  return (
    <Marker
      position={[spot.latitude, spot.longitude]}
      icon={icon}
      title={spot.title}
      zIndexOffset={active ? 500 : 0}
      eventHandlers={handlers}
    />
  );
}
