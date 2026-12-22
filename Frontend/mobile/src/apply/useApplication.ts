import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { router } from 'expo-router'
import type { RoleId } from '../api/account'
import { applicationsApi, stepsFor, type Application, type ApplicationSummary, type ApplicationType, type StepBodies, type StepName, type Versioned } from '../api/applications'
import { ApiError } from '../api/client'
import { useMe } from '../auth/useMe'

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

/**
 * The application of the active provider role while it is not approved yet (a re-review round of an approved
 * provider doesn't count: that provider keeps working, D-079). `app` is undefined once approved.
 */
export function usePendingApplication() {
  const me = useMe()
  const mine = useMyApplications(!!me.data)
  const main = mine.data ? mainApplication(mine.data.items, me.data?.activeRole) : undefined
  const pending = main && main.status !== 'Approved' ? main : undefined
  const app = useApplication(pending?.applicationId)
  const failed = me.isError ? me : mine.isError ? mine : app.isError ? app : undefined
  return {
    loading: !me.data || mine.isPending || (!!pending && app.isPending),
    failed,
    app: app.data && !app.data.data.isReReview ? app.data.data : undefined,
  }
}

/** Steps can be changed only while the application is a draft or changes were asked for. */
export const isEditable = (status: string) => status === 'Draft' || status === 'ChangesRequested'

/**
 * Saves one step with the ETag of the version on screen (If-Match). "Save and continue" opens the next step (or the
 * review after the last); "Save draft" stays. A 409/412 reloads the application so the next save can go through.
 */
export function useSaveStep<S extends StepName>(versioned: Versioned<Application>, step: S) {
  const queryClient = useQueryClient()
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
        router.replace(following ? { pathname: '/apply/[step]', params: { step: following } } : '/apply/review')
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
