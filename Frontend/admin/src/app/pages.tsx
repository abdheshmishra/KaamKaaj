import { lazy } from 'react'
import { Navigate } from 'react-router'
import { usePermissions } from '../auth/useMe'
import { buttonClass } from '../components/buttonClass'
import { EmptyState } from '../components/States'
import { firstScreen } from './navigation'

// Each screen loads when first opened (smaller first download); the shell shows a progress bar meanwhile.
export const DashboardPage = lazy(() => import('../dashboard/DashboardPage'))
export const KycQueuePage = lazy(() => import('../kyc/KycQueuePage'))
export const KycDetailPage = lazy(() => import('../kyc/KycDetailPage'))
export const CategoriesPage = lazy(() => import('../catalog/CategoriesPage'))
export const ServicesPage = lazy(() => import('../catalog/ServicesPage'))
export const ServiceFormPage = lazy(() => import('../catalog/ServiceFormPage'))
export const PricingPage = lazy(() => import('../catalog/PricingPage'))
export const UsersPage = lazy(() => import('../people/UsersPage'))
export const UserDetailPage = lazy(() => import('../people/UserDetailPage'))
export const ProvidersPage = lazy(() => import('../people/ProvidersPage'))
export const ProviderDetailPage = lazy(() => import('../people/ProviderDetailPage'))
export const BookingsPage = lazy(() => import('../bookings/BookingsPage'))
export const BookingDetailPage = lazy(() => import('../bookings/BookingDetailPage'))
export const CasesPage = lazy(() => import('../cases/CasesPage'))
export const CaseDetailPage = lazy(() => import('../cases/CaseDetailPage'))
export const FraudFlagsPage = lazy(() => import('../trust/FraudFlagsPage'))
export const FraudFlagDetailPage = lazy(() => import('../trust/FraudFlagDetailPage'))
export const ReviewsPage = lazy(() => import('../trust/ReviewsPage'))
export const MyCasesPage = lazy(() => import('../support/MyCasesPage'))
export const SupportCaseDetailPage = lazy(() => import('../support/SupportCaseDetailPage'))
export const PaymentsPage = lazy(() => import('../money/PaymentsPage'))
export const PaymentDetailPage = lazy(() => import('../money/PaymentDetailPage'))
export const RefundDetailPage = lazy(() => import('../money/RefundDetailPage'))
export const PayoutsPage = lazy(() => import('../money/PayoutsPage'))
export const PayoutRunPage = lazy(() => import('../money/PayoutRunPage'))
export const ProviderStatementPage = lazy(() => import('../money/ProviderStatementPage'))
export const ReportsPage = lazy(() => import('../reports/ReportsPage'))
export const AuditPage = lazy(() => import('../audit/AuditPage'))
export const SettingsPage = lazy(() => import('../settings/SettingsPage'))
export const StaffPage = lazy(() => import('../staff/StaffPage'))
export const StaffDetailPage = lazy(() => import('../staff/StaffDetailPage'))

/** "/": the dashboard for those who may see it, otherwise the first screen they can open (AD-01 states). */
export function Home() {
  const permissions = usePermissions()
  if (permissions.has('dashboard.view')) return <DashboardPage />
  const first = firstScreen(permissions)
  if (first) return <Navigate to={first} replace />
  return <EmptyState title="Nothing to show here yet" message="No screen is open to your role yet. Ask an administrator for the permissions you need." />
}

export function NotFound() {
  return <EmptyState title="We couldn't find this page" message="Check the address, or go back to the start." action={<a className={buttonClass()} href={import.meta.env.BASE_URL}>Go to start</a>} />
}
