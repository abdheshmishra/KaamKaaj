import * as Linking from 'expo-linking'
import { apiBase } from '../api/config'
import type { OnlineCheckout } from '../api/payments'

/**
 * Where the payment company sends the customer back: this app's pay screen (`workermarketplace://booking/…/pay`), which
 * then asks the server to check the payment. The server only accepts return addresses it knows (Payments:ReturnUrlPrefixes).
 */
export function returnUrl(bookingId: string, paymentId: string): string {
  return Linking.createURL(`booking/${bookingId}/pay`, { queryParams: { paymentId } })
}

/**
 * Opens the payment company's page in the phone's browser. The test gateway (and Khalti) start with a plain link; a
 * company that needs a posted form (eSewa) is handled when its real adapter is added (step 9.9) — until then false.
 */
export async function openCheckout(launch: OnlineCheckout['launch']): Promise<boolean> {
  if (launch.httpMethod !== 'GET') return false
  await Linking.openURL(checkoutUrl(launch.url))
  return true
}

/**
 * The server may give the test gateway's page as a path on its own host ("/api/v1/test-gateway/…"); the website opens
 * that as it is, but a phone's browser needs the full address, so the API's host goes in front.
 */
export function checkoutUrl(url: string): string {
  if (/^[a-z][a-z0-9+.-]*:/i.test(url)) return url
  const host = apiBase.replace(/\/api\/v1$/, '')
  return host + (url.startsWith('/') ? url : '/' + url)
}
