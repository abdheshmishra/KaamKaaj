import { api } from './client'

/** The owner's legal texts (D-130). `text` is null until the owner's text for the current version is in. */
export type LegalDocument = 'terms' | 'privacy' | 'provider-agreement'

export interface LegalText {
  document: LegalDocument
  version: string
  language: string
  text: string | null
}

export const legalApi = {
  text: (document: LegalDocument) => api<LegalText>(`/legal/${document}`),
}
