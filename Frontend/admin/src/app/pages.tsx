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

/** "/": the dashboard for those who may see it, otherwise the first screen they can open (AD-01 states). */
export function Home() {
  const permissions = usePermissions()
  if (permissions.has('dashboard.view')) return <DashboardPage />
  const first = firstScreen(permissions)
  if (first) return <Navigate to={first} replace />
  return <EmptyState title="Nothing to show here yet" message="The screens for your role are on their way. Your cases will appear here." />
}

export function NotFound() {
  return <EmptyState title="We couldn't find this page" message="Check the address, or go back to the start." action={<a className={buttonClass()} href="/">Go to start</a>} />
}
