export interface ReasonValue { code: string; note: string }

export const noReason: ReasonValue = { code: '', note: '' }

/** Checks a reason before sending. A required list needs a choice, and "Other" then needs a note. */
export function reasonProblems(value: ReasonValue, optional: boolean, required: string): { code?: string; note?: string } {
  return {
    ...(!optional && !value.code ? { code: required } : {}),
    ...(!optional && value.code === 'other' && !value.note.trim() ? { note: required } : {}),
  }
}
