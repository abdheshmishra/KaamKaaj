/**
 * Links into the app (step 7.6): from a notification's `url`, or from outside (an SMS, the website) as
 * `workermarketplace://…` (customer app) or `workermarketplace-provider://…` (provider app). Only the screens a
 * message can be about are opened; anything else is ignored rather than guessed.
 */
const schemes = /^(?:workermarketplace(?:-provider)?:\/\/\/?|\/)/
const screens = [
  /^booking\/[\w-]+(?:\/(?:review|prices|check|chat|pay|receipt))?$/, // a customer's booking
  /^quotes\/[\w-]+(?:\/compare)?$/, // a customer's quote request
  /^cases\/[\w-]+$/, // a help case
  /^work\/job\/[\w-]+(?:\/chat)?$/, // a provider's job (or its chat)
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

/**
 * The app screen for a notification's website page (`deepLink`, D-096): the list shows website paths, the push carries
 * the app link. Null when the app has no such screen (the notification still shows; tapping only marks it read).
 */
export function hrefFromWebPath(path: string): string | null {
  const p = path.split(/[?#]/)[0].replace(/\/$/, '')
  const rules: [RegExp, (id: string, sub?: string) => string][] = [
    [/^\/bookings\/([\w-]+)$/, (id) => `/booking/${id}`],
    [/^\/bookings\/([\w-]+)\/(check|review|chat|pay|receipt)$/, (id, sub) => `/booking/${id}/${sub}`],
    [/^\/bookings\/([\w-]+)\/quotes$/, (id) => `/booking/${id}/prices`],
    [/^\/quotes\/([\w-]+)$/, (id) => `/quotes/${id}`],
    [/^\/cases\/([\w-]+)$/, (id) => `/cases/${id}`],
    [/^\/work\/jobs\/([\w-]+)$/, (id) => `/work/job/${id}`],
    [/^\/work\/jobs\/([\w-]+)\/chat$/, (id) => `/work/job/${id}/chat`],
    [/^\/work\/requests\/([\w-]+)$/, (id) => `/work/request/${id}`],
    [/^\/work\/reviews$/, () => '/work/reviews'],
  ]
  for (const [pattern, to] of rules) {
    const m = pattern.exec(p)
    if (m) return to(m[1], m[2])
  }
  return null
}
