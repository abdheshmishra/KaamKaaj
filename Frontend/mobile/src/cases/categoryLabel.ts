import type { TFunction } from 'i18next'
import type { CaseCategory } from '../api/cases'

/** A category in the app's words when it knows the code (no Nepali labels on the server yet, KI-016), else the server's. */
export function categoryLabel(t: TFunction, category: CaseCategory): string {
  return t(`report.category.${category.code}`, {
    defaultValue: t(`cases.topic.${category.code}`, { defaultValue: category.label }),
  })
}
