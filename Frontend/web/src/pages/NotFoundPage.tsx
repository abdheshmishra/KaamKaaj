import { ErrorState } from '../components/States'
import { ApiError } from '../api/client'

export function NotFoundPage() {
  return <ErrorState error={new ApiError(404, 'NOT_FOUND', 'Not found', null)} />
}
