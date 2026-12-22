/**
 * Links into the app (step 7.6): from a notification's `url`, or from outside (an SMS, the website) as
 * `workermarketplace://…` (customer app) or `workermarketplace-provider://…` (provider app). Only the screens a
 * message can be about are opened; anything else is ignored rather than guessed.
 */
const schemes = /^(?:workermarketplace(?:-provider)?:\/\/\/?|\/)/
const screens = [
  /^booking\/[\w-]+(?:\/(?:review|prices|check))?$/, // a customer's booking
  /^quotes\/[\w-]+(?:\/compare)?$/, // a customer's quote request
  /^cases\/[\w-]+$/, // a help case
  /^work\/job\/[\w-]+$/, // a provider's job
  /^work\/request\/[\w-]+$/, // a quote request sent to a provider
  /^not-provider$/, // invitations to join a company
  /^work\/team$/, // a company admin's team
]

/** The app screen for a link, or null when it isn't one the app opens. */
export function hrefFromLink(url: string): string | null {
  const match = schemes.exec(url.trim())
  if (!match) return null
  const path = url.trim().slice(match[0].length).split(/[?#]/)[0].replace(/\/$/, '')
  return screens.some((screen) => screen.test(path)) ? `/${path}` : null
}
