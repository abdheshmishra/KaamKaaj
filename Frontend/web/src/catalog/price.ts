import type { TFunction } from 'i18next'
import type { PriceBasis, ServicePricing } from '../api/catalog'
import { formatMoney, formatNumber } from '../format/format'

/** The one-line price on service cards (C-03, D-011 range). */
export function priceLine(t: TFunction, service: ServicePricing, language: string): string {
  const min = service.minPrice
  if (service.bookingMode === 'Quotation' || min === null || !service.priceBasis) return t('price.byQuote')
  const money = formatMoney(min, language)
  switch (service.priceBasis) {
    case 'PerUnit': return t('price.fromPerUnit', { money, unit: service.unitName ?? t('price.unit') })
    case 'PerHour': return t('price.fromPerHour', { money, hours: formatNumber(service.minHours ?? 1, language) })
    case 'StartingFrom': return t('price.fromPlusQuote', { money })
    default: return t('price.from', { money })
  }
}

/** "How the price works" on the service page (C-04). */
export function priceExplained(t: TFunction, service: ServicePricing, language: string): string {
  if (service.bookingMode === 'Quotation' || service.minPrice === null || !service.priceBasis) return t('price.quoteOnly')
  const min = formatMoney(service.minPrice, language)
  const max = formatMoney(service.maxPrice ?? service.minPrice, language)
  switch (service.priceBasis) {
    case 'PerUnit': return t('price.rangePerUnit', { min, max, unit: service.unitName ?? t('price.unit') })
    case 'PerHour': return t('price.rangePerHour', { min, max, hours: formatNumber(service.minHours ?? 1, language) })
    case 'StartingFrom': return t('price.rangeStartingFrom', { min })
    default: return t('price.rangeFixed', { min, max })
  }
}

/** A provider's own rate (C-06, C-07): "Rs. 650 fixed", "Rs. 400 per hour". */
export function rateText(t: TFunction, rate: number, basis: PriceBasis | null, unitName: string | null,
  language: string): string {
  const money = formatMoney(rate, language)
  switch (basis) {
    case 'PerUnit': return t('price.ratePerUnit', { money, unit: unitName ?? t('price.unit') })
    case 'PerHour': return t('price.ratePerHour', { money })
    case 'StartingFrom': return t('price.rateFrom', { money })
    default: return t('price.rateFixed', { money })
  }
}

/** Whether a customer must say how many units or hours (FR-BKF-012). */
export function needsQuantity(basis: PriceBasis | null): boolean {
  return basis === 'PerUnit' || basis === 'PerHour'
}

/** "3 hours" for per-hour jobs, "4 rooms" for per-unit ones. */
export function qtyText(t: TFunction, qty: number, basis: PriceBasis | null, unitName: string | null, language: string): string {
  return basis === 'PerHour' ? t('confirm.hours', { count: qty, n: formatNumber(qty, language) })
    : `${formatNumber(qty, language)} ${unitName ?? t('price.unit')}`
}
