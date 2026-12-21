import en from './en.json'
import ne from './ne.json'

/** Every text exists in both languages (FR-LOC-001); plural forms may differ, so only their base names are compared. */
function keys(value: unknown, prefix = ''): string[] {
  if (typeof value !== 'object' || value === null) return [prefix.replace(/_(one|other|few|many|two|zero)$/, '')]
  return Object.entries(value).flatMap(([k, v]) => keys(v, prefix ? `${prefix}.${k}` : k))
}

it('English and Nepali have the same texts', () => {
  const missingInNepali = [...new Set(keys(en))].filter((k) => !new Set(keys(ne)).has(k))
  const missingInEnglish = [...new Set(keys(ne))].filter((k) => !new Set(keys(en)).has(k))
  expect(missingInNepali).toEqual([])
  expect(missingInEnglish).toEqual([])
})
