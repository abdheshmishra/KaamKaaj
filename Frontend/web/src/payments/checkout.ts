import type { OnlineCheckout } from '../api/payments'

/** Sends the browser to the payment company's page (GET link or POSTed form, as the company asks). */
export function openCheckout(launch: OnlineCheckout['launch']) {
  if (launch.httpMethod === 'GET') {
    window.location.assign(launch.url)
    return
  }
  const form = document.createElement('form')
  form.method = 'POST'
  form.action = launch.url
  for (const [name, value] of Object.entries(launch.formFields)) {
    const input = document.createElement('input')
    input.type = 'hidden'
    input.name = name
    input.value = value
    form.appendChild(input)
  }
  document.body.appendChild(form)
  form.submit()
}
