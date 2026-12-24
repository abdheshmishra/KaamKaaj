/** The first server error for a field (`errors.nameEn[0]`) as readable text. */
export function fieldError(errors: Record<string, string[]> | undefined, field: string): string | null {
  const key = Object.keys(errors ?? {}).find((k) => k.toLowerCase() === field.toLowerCase())
  const code = key ? errors![key][0] : null
  if (!code) return null
  const known: Record<string, string> = {
    REQUIRED: 'This is required.', MAX_LENGTH: 'This is too long.', MIN_LENGTH: 'This is too short.',
    DUPLICATE_NAME: 'Another item already has this name.', INVALID_VALUE: 'Choose a valid value.', OUT_OF_RANGE: 'This is out of range.',
    INVALID_FORMAT: 'Check the format.', PASSWORD_POLICY: 'Use at least 12 characters.',
  }
  return known[code] ?? code.replace(/_/g, ' ').toLowerCase()
}
