import { api, apiWithEtag, newIdempotencyKey } from './client'

/** Provider sign-up (KYC) applications — API §6, screens P-01…P-09, CO-01, CO-02 (D-079). */
export type ApplicationType = 'Individual' | 'Company' | 'Member' | 'IdChange'
export type ApplicationStatus = 'Draft' | 'Submitted' | 'UnderReview' | 'ChangesRequested' | 'Approved' | 'Rejected'
export type StepName = 'personal' | 'documents' | 'services' | 'rates' | 'areas' | 'availability' | 'company' | 'company-documents'
export type StepStateValue = 'Complete' | 'Missing' | 'ChangesRequested'

/** The steps of each kind of application, in the order they are filled in. */
export const stepsFor = (type: ApplicationType): StepName[] =>
  type === 'Individual' ? ['personal', 'documents', 'services', 'rates', 'areas', 'availability']
    : type === 'Company' ? ['company', 'company-documents', 'services', 'rates', 'areas', 'availability']
      : ['personal', 'documents']

export interface ApplicationSummary {
  applicationId: string
  type: ApplicationType
  status: ApplicationStatus
  currentStep: StepName | null
  submittedAtUtc: string | null
  reapplyAllowedFromUtc: string | null
}

export interface MyApplications {
  items: ApplicationSummary[]
  pendingInvitation: { invitationId: string; companyTradeName: string; expiresAtUtc: string } | null
}

export interface FileRef { fileId: string; url?: string; expiresAtUtc?: string }

export interface PersonalData {
  legalFullName: string
  dateOfBirth: string
  gender: string | null
  photo: FileRef | null
  addressText: string
  homeWardId: number | null
  emergencyContactName: string
  emergencyContactPhone: string
  emergencyContactRelation: string | null
}

export interface DocumentData {
  documentType: string
  fileId: string
  reviewStatus: string
  documentNumber: string | null
  issueDistrictId: number | null
}

export interface CompanyData {
  legalName: string
  tradeName: string
  registrationNo: string
  panVatNo: string
  officeAddressText: string
  officeWardId: number | null
  contactPhone: string
  email: string | null
  representativeTitle: string
  logo: FileRef | null
}

export interface DayHours { dayOfWeek: number; ranges: { start: string; end: string }[] }

export interface Application {
  applicationId: string
  type: ApplicationType
  status: ApplicationStatus
  currentStep: StepName | null
  providerId: string | null
  companyId: string | null
  previousApplicationId: string | null
  steps: { step: StepName; state: StepStateValue }[]
  submittedAtUtc: string | null
  decision: { status: ApplicationStatus; reason: { code: string; label: string } | string | null; note: string | null; reviewedAtUtc: string | null } | null
  reapplyAllowedFromUtc: string | null
  data: {
    personal: PersonalData | null
    documents: DocumentData[]
    services: { serviceId: string; name: string }[]
    experienceYears: number | null
    rates: { serviceId: string; rate: number | null; rateStatus: string }[]
    wardIds: number[]
    weekly: DayHours[]
    company: CompanyData | null
  }
  isReReview: boolean
  history: { applicationId: string; status: ApplicationStatus; submittedAtUtc: string | null; reviewedAtUtc: string | null; reason: string | null }[]
  providerAgreementVersion: string
}

export interface Versioned<T> { data: T; etag: string | null }

/** Body of each step's PUT. */
export interface StepBodies {
  personal: {
    legalFullName: string; dateOfBirth: string; gender: string | null; photoUploadId: string | null; addressText: string
    homeWardId: number | null; emergencyContactName: string; emergencyContactPhone: string; emergencyContactRelation: string | null
  }
  documents: {
    idDocumentKind: 'Citizenship' | 'NationalId'; frontUploadId: string | null; backUploadId: string | null
    selfieUploadId: string | null; documentNumber: string; issueDistrictId: number | null; consentGiven: boolean
  }
  services: { services: { serviceId: string }[]; experienceYears: number | null; evidence: { kind: string; uploadId: string }[] }
  rates: { rates: { serviceId: string; rate: number | null }[] }
  areas: { wardIds: number[] }
  availability: { weekly: DayHours[] }
  company: {
    legalName: string; tradeName: string; registrationNo: string; panVatNo: string; officeAddressText: string
    officeWardId: number | null; contactPhone: string; email: string | null; representativeTitle: string; logoUploadId: string | null
  }
  'company-documents': {
    registrationCertificateUploadId: string | null; panVatCertificateUploadId: string | null
    authorityLetterUploadId: string | null; consentGiven: boolean
  }
}

export const applicationsApi = {
  mine: () => api<MyApplications>('/provider-applications/me'),
  get: (id: string) => apiWithEtag<Application>(`/provider-applications/${id}`),
  start: (type: ApplicationType) =>
    apiWithEtag<Application>('/provider-applications', { method: 'POST', body: { type }, idempotencyKey: newIdempotencyKey() }),
  saveStep: <S extends StepName>(id: string, step: S, body: StepBodies[S], etag: string | null) =>
    apiWithEtag<Application>(`/provider-applications/${id}/${step}`, { method: 'PUT', body, ifMatch: etag ?? undefined }),
  submit: (id: string, providerAgreementVersion: string) =>
    api<Application>(`/provider-applications/${id}/submit`, {
      method: 'POST', idempotencyKey: newIdempotencyKey(), body: { providerAgreementVersion, confirmInformationTrue: true },
    }),
}
