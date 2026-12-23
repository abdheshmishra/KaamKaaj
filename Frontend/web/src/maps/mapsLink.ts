/**
 * A link that opens the pin in the person's own maps (D-102): on a phone it opens the maps app, on a computer the
 * maps website. Only the two numbers are sent, nothing about the customer.
 */
export function mapsLink(latitude: number, longitude: number) {
  return `https://www.google.com/maps/search/?api=1&query=${latitude},${longitude}`
}
