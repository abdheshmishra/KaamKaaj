import * as Linking from 'expo-linking'
import { apiBase } from '../api/config'
import { checkoutUrl, openCheckout } from '../payments/checkout'

jest.mock('expo-linking', () => ({ openURL: jest.fn(async () => true), createURL: jest.fn() }))

const host = apiBase.replace(/\/api\/v1$/, '')

test('a payment page given as a path on the server gets the server address in front', () => {
  expect(checkoutUrl('/api/v1/test-gateway/checkout/TG-1')).toBe(`${host}/api/v1/test-gateway/checkout/TG-1`)
})

test('a full payment page address is left as it is', () => {
  expect(checkoutUrl('https://pay.example.com/start?x=1')).toBe('https://pay.example.com/start?x=1')
})

test('the phone browser is opened with the full address; a posted form is not opened yet', async () => {
  await expect(openCheckout({ httpMethod: 'GET', url: '/api/v1/test-gateway/checkout/TG-2', formFields: {} })).resolves.toBe(true)
  expect(Linking.openURL).toHaveBeenCalledWith(`${host}/api/v1/test-gateway/checkout/TG-2`)
  await expect(openCheckout({ httpMethod: 'POST', url: 'https://pay.example.com/form', formFields: {} })).resolves.toBe(false)
  expect(Linking.openURL).toHaveBeenCalledTimes(1)
})
