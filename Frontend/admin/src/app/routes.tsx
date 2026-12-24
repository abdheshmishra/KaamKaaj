import type { ReactNode } from 'react'
import type { RouteObject } from 'react-router'
import { RequirePermission, RequireSignIn } from '../auth/RequireStaff'
import { SetPasswordPage } from '../signin/SetPasswordPage'
import { SignInPage } from '../signin/SignInPage'
import { AdminShell } from './AdminShell'
import {
  BookingDetailPage, BookingsPage, CaseDetailPage, CasesPage, CategoriesPage, FraudFlagDetailPage, FraudFlagsPage, Home,
  KycDetailPage, KycQueuePage, MyCasesPage, NotFound, PricingPage, ProviderDetailPage, ProvidersPage, ReviewsPage,
  ServiceFormPage, ServicesPage, SupportCaseDetailPage, UserDetailPage, UsersPage,
  AuditPage, PaymentDetailPage, PaymentsPage, PayoutRunPage, PayoutsPage, ProviderStatementPage, RefundDetailPage, ReportsPage,
  SettingsPage, StaffDetailPage, StaffPage,
} from './pages'

function guard(permission: string, element: ReactNode) {
  return <RequirePermission permission={permission}>{element}</RequirePermission>
}

export const routes: RouteObject[] = [
  { path: '/sign-in', element: <SignInPage /> },
  { path: '/password/:token', element: <SetPasswordPage /> },
  {
    path: '/',
    element: <RequireSignIn><AdminShell /></RequireSignIn>,
    children: [
      { index: true, element: <Home /> },
      { path: 'kyc', element: guard('kyc.review', <KycQueuePage />) },
      { path: 'kyc/:id', element: guard('kyc.review', <KycDetailPage />) },
      { path: 'catalog/categories', element: guard('catalog.manage', <CategoriesPage />) },
      { path: 'catalog/services', element: guard('catalog.manage', <ServicesPage />) },
      { path: 'catalog/services/new', element: guard('catalog.manage', <ServiceFormPage />) },
      { path: 'catalog/services/:id', element: guard('catalog.manage', <ServiceFormPage />) },
      { path: 'catalog/pricing', element: guard('pricing.manage', <PricingPage />) },
      { path: 'people/users', element: guard('users.view', <UsersPage />) },
      { path: 'people/users/:id', element: guard('users.view', <UserDetailPage />) },
      { path: 'people/providers', element: guard('users.view', <ProvidersPage />) },
      { path: 'people/providers/:id', element: guard('users.view', <ProviderDetailPage />) },
      { path: 'bookings', element: guard('bookings.view', <BookingsPage />) },
      { path: 'bookings/:id', element: guard('bookings.view', <BookingDetailPage />) },
      { path: 'cases', element: guard('disputes.view', <CasesPage />) },
      { path: 'cases/:id', element: guard('disputes.view', <CaseDetailPage />) },
      { path: 'trust/flags', element: guard('fraud.manage', <FraudFlagsPage />) },
      { path: 'trust/flags/:id', element: guard('fraud.manage', <FraudFlagDetailPage />) },
      { path: 'trust/reviews', element: guard('reviews.moderate', <ReviewsPage />) },
      { path: 'support/cases', element: guard('cases.assigned', <MyCasesPage />) },
      { path: 'support/cases/:id', element: guard('cases.assigned', <SupportCaseDetailPage />) },
      { path: 'money/payments', element: guard('payments.view', <PaymentsPage />) },
      { path: 'money/payments/:id', element: guard('payments.view', <PaymentDetailPage />) },
      { path: 'money/refunds/:id', element: guard('payments.view', <RefundDetailPage />) },
      { path: 'money/payouts', element: guard('payments.view', <PayoutsPage />) },
      { path: 'money/payouts/runs/:id', element: guard('payments.view', <PayoutRunPage />) },
      { path: 'money/payouts/providers/:id', element: guard('payments.view', <ProviderStatementPage />) },
      { path: 'reports', element: guard('reports.view', <ReportsPage />) },
      { path: 'audit', element: guard('audit.view', <AuditPage />) },
      { path: 'settings', element: guard('settings.manage', <SettingsPage />) },
      { path: 'staff', element: guard('staff.manage', <StaffPage />) },
      { path: 'staff/:id', element: guard('staff.manage', <StaffDetailPage />) },
      { path: '*', element: <NotFound /> },
    ],
  },
]
