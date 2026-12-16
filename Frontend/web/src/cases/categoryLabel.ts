import type { TFunction } from 'i18next'
import type { CaseCategory } from '../api/cases'

/**
 * A category in the app's own words when it knows the code (the server has no Nepali labels yet, KI-016), otherwise
 * the server's label.
 */
export function categoryLabel(t: TFunction, category: CaseCategory): string {
  return t(`report.category.${category.code}`, {
    defaultValue: t(`cases.topic.${category.code}`, { defaultValue: category.label }),
  })
}
