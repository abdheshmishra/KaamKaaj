import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useNavigate } from 'react-router'
import type { RoleId } from '../api/account'
import { applicationsApi, stepsFor, type Application, type ApplicationSummary, type ApplicationType, type StepBodies, type StepName, type Versioned } from '../api/applications'
import { ApiError } from '../api/client'

export const myApplicationsKey = ['applications', 'me'] as const
export const applicationKey = (id: string) => ['applications', id] as const

export function useMyApplications(enabled = true) {
  return useQuery({ queryKey: myApplicationsKey, queryFn: applicationsApi.mine, enabled })
}

export function useApplication(id: string | undefined) {
  return useQuery({ queryKey: applicationKey(id ?? ''), queryFn: () => applicationsApi.get(id!), enabled: !!id })
}

/** The application that decides whether this person can work: by active role, else the first sign-up track. */
export function mainApplication(items: ApplicationSummary[], role: RoleId | undefined): ApplicationSummary | undefined {
  const wanted: ApplicationType[] = role === 'IndividualWorker' ? ['Individual']
    : role === 'CompanyAdmin' ? ['Company'] : role === 'CompanyMember' ? ['Member'] : ['Individual', 'Company']
  return items.find((item) => wanted.includes(item.type))
}

/** Steps can be changed only while the application is a draft or changes were asked for. */
export const isEditable = (status: string) => status === 'Draft' || status === 'ChangesRequested'

/**
 * Saves one step with the ETag of the version on screen (If-Match). "Save and continue" goes to the next step (or the
 * list after the last); "Save draft" stays. A 409/412 reloads the application so the next save can go through.
 */
export function useSaveStep<S extends StepName>(versioned: Versioned<Application>, step: S) {
  const queryClient = useQueryClient()
  const navigate = useNavigate()
  const app = versioned.data
  const steps = stepsFor(app.type)
  return useMutation({
    mutationFn: ({ body }: { body: StepBodies[S]; next: boolean }) =>
      applicationsApi.saveStep(app.applicationId, step, body, versioned.etag),
    onSuccess: (fresh, { next }) => {
      queryClient.setQueryData(applicationKey(app.applicationId), fresh)
      void queryClient.invalidateQueries({ queryKey: myApplicationsKey })
      if (next) {
        const following = steps[steps.indexOf(step) + 1]
        void navigate(following ? `/work/apply/${following}` : '/work/apply')
        window.scrollTo({ top: 0 }) // A new step starts at its title, not where the last one was left.
      }
    },
    onError: (error) => {
      if (error instanceof ApiError && (error.status === 412 || error.status === 409)) {
        void queryClient.invalidateQueries({ queryKey: applicationKey(app.applicationId) })
      }
    },
  })
}

export type SaveStep<S extends StepName> = ReturnType<typeof useSaveStep<S>>
