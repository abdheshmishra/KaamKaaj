import 'leaflet/dist/leaflet.css'
import L from 'leaflet'
import { useEffect, useRef } from 'react'
import { useTranslation } from 'react-i18next'
import styles from './Maps.module.css'

export interface Pin {
  latitude: number
  longitude: number
}

/** Where the map opens when there is no pin yet: central Kathmandu (pilot area). */
const kathmandu: L.LatLngTuple = [27.7172, 85.324]

/** Six decimals (about 10 cm), as the database keeps them. */
const round = (value: number) => Math.round(value * 1e6) / 1e6

/**
 * Leaflet map with one pin (D-095, D-102). Editable: tap the map or drag the pin. Loaded only when needed
 * (React.lazy), so the map code is not part of every page. Development tiles: OpenStreetMap; the production tile
 * provider is chosen before launch (D-095).
 */
export default function PinMap({ value, onChange, label, compact = false }: {
  value: Pin | null
  onChange?: (pin: Pin) => void
  label: string
  compact?: boolean
}) {
  const { t } = useTranslation()
  const box = useRef<HTMLDivElement>(null)
  const map = useRef<L.Map | null>(null)
  const marker = useRef<L.Marker | null>(null)
  const changed = useRef(onChange)
  useEffect(() => { changed.current = onChange }, [onChange])

  // The map is made once; the pin follows `value` below.
  useEffect(() => {
    if (!box.current) return
    const created = L.map(box.current, { scrollWheelZoom: false })
      .setView(kathmandu, 13)
    L.tileLayer('https://tile.openstreetmap.org/{z}/{x}/{y}.png', {
      maxZoom: 19,
      attribution: '&copy; <a href="https://www.openstreetmap.org/copyright">OpenStreetMap</a>',
    }).addTo(created)
    if (changed.current) {
      created.on('click', (event: L.LeafletMouseEvent) =>
        changed.current?.({ latitude: round(event.latlng.lat), longitude: round(event.latlng.lng) }))
    }
    map.current = created
    return () => {
      created.remove()
      map.current = null
      marker.current = null
    }
  }, [])

  useEffect(() => {
    const current = map.current
    if (!current) return
    if (!value) {
      marker.current?.remove()
      marker.current = null
      return
    }
    const at: L.LatLngTuple = [value.latitude, value.longitude]
    if (!marker.current) {
      const editable = !!changed.current
      marker.current = L.marker(at, {
        draggable: editable,
        keyboard: false,
        icon: L.divIcon({ className: styles.pinIcon, html: '<span></span>', iconSize: [28, 28], iconAnchor: [14, 28] }),
        title: t('maps.pinTitle'),
        alt: t('maps.pinTitle'),
      }).addTo(current)
      marker.current.on('dragend', () => {
        const moved = marker.current?.getLatLng()
        if (moved) changed.current?.({ latitude: round(moved.lat), longitude: round(moved.lng) })
      })
      // No zoom animation: leaving the page mid-animation made Leaflet fail on the removed map (_leaflet_pos).
      current.setView(at, Math.max(current.getZoom(), 16), { animate: false })
    } else {
      marker.current.setLatLng(at)
      if (!current.getBounds().contains(at)) current.panTo(at)
    }
  }, [value, t])

  return <div ref={box} className={[styles.map, compact ? styles.small : ''].join(' ')} role="application" aria-label={label} data-testid="pin-map" />
}
