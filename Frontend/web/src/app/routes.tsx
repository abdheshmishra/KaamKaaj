import type { RouteObject } from 'react-router'
import { AccountStatusPage } from '../account/AccountStatusPage'
import { AddressesPage } from '../account/AddressesPage'
import { AddressFormPage } from '../account/AddressFormPage'
import { ChooseRolePage } from '../account/ChooseRolePage'
import { CodePage } from '../account/CodePage'
import { CompleteProfilePage } from '../account/CompleteProfilePage'
import { HelpPage } from '../account/HelpPage'
import { ProfilePage } from '../account/ProfilePage'
import { SignInPage } from '../account/SignInPage'
import { WelcomePage } from '../account/WelcomePage'
import { RequireSignIn } from '../auth/RequireSignIn'
import { AccountPage } from '../pages/AccountPage'
import { HomePage } from '../pages/HomePage'
import { NotFoundPage } from '../pages/NotFoundPage'
import { LoadingState } from '../components/States'
import { AppShell } from './AppShell'
import { FocusLayout } from './FocusLayout'
import { CategoryPage } from '../catalog/CategoryPage'
import { ServicePage } from '../catalog/ServicePage'

export const routes: RouteObject[] = [
  {
    element: <AppShell />,
    HydrateFallback: LoadingState,
    children: [
      { index: true, element: <HomePage /> },
      { path: 'account', element: <AccountPage /> },
      { path: 'help', element: <HelpPage /> },
      { path: 'help/:topic', element: <HelpPage /> },
      { path: 'categories/:categoryId', element: <CategoryPage /> },
      { path: 'services/:serviceId', element: <ServicePage /> },
      // Booking and provider pages load on demand: they bring the Nepali calendar converter.
      { path: 'services/:serviceId/book', lazy: async () => ({ Component: (await import('../booking/WhereWhenPage')).WhereWhenPage }) },
      { path: 'services/:serviceId/providers', lazy: async () => ({ Component: (await import('../booking/ProvidersPage')).ProvidersPage }) },
      // P-22: the SMS link opens without sign-in; joining asks to sign in first.
      { path: 'invite/:token', lazy: async () => ({ Component: (await import('../work/company/InvitationPage')).InvitationPage }) },
      { path: 'providers/:providerId', lazy: async () => ({ Component: (await import('../providers/ProviderProfilePage')).ProviderProfilePage }) },
      {
        element: <RequireSignIn reason="bookings" />,
        children: [
          { path: 'bookings', lazy: async () => ({ Component: (await import('../pages/BookingsPage')).BookingsPage }) },
          { path: 'bookings/:bookingId', lazy: async () => ({ Component: (await import('../booking/BookingDetailPage')).BookingDetailPage }) },
          { path: 'bookings/:bookingId/cancel', lazy: async () => ({ Component: (await import('../booking/CancelPage')).CancelPage }) },
          { path: 'bookings/:bookingId/check', lazy: async () => ({ Component: (await import('../booking/CheckWorkPage')).CheckWorkPage }) },
          { path: 'bookings/:bookingId/report', lazy: async () => ({ Component: (await import('../booking/ReportProblemPage')).ReportProblemPage }) },
          { path: 'bookings/:bookingId/pay', lazy: async () => ({ Component: (await import('../payments/PaymentPage')).PaymentPage }) },
          { path: 'bookings/:bookingId/receipt', lazy: async () => ({ Component: (await import('../payments/ReceiptPage')).ReceiptPage }) },
          { path: 'bookings/:bookingId/review', lazy: async () => ({ Component: (await import('../reviews/WriteReviewPage')).WriteReviewPage }) },
          { path: 'bookings/:bookingId/chat', lazy: async () => { const { ChatPage } = await import('../chat/ChatPage'); return { Component: () => <ChatPage side="customer" /> } } },
          { path: 'messages', lazy: async () => { const { MessagesPage } = await import('../chat/MessagesPage'); return { Component: () => <MessagesPage side="customer" /> } } },
          { path: 'bookings/:bookingId/quotes', lazy: async () => ({ Component: (await import('../quotes/BookingQuotesPage')).BookingQuotesPage }) },
          { path: 'quotes', lazy: async () => ({ Component: (await import('../quotes/QuoteRequestsPage')).QuoteRequestsPage }) },
          { path: 'quotes/:requestId', lazy: async () => ({ Component: (await import('../quotes/QuoteRequestPage')).QuoteRequestPage }) },
          { path: 'quotes/:requestId/compare', lazy: async () => ({ Component: (await import('../quotes/ComparePage')).ComparePage }) },
        ],
      },
      {
        element: <RequireSignIn reason="quotes" />,
        children: [{ path: 'services/:serviceId/quotes/new', lazy: async () => ({ Component: (await import('../quotes/QuoteRequestFormPage')).QuoteRequestFormPage }) },],
      },
      {
        element: <RequireSignIn reason="booking" />,
        children: [{ path: 'services/:serviceId/confirm', lazy: async () => ({ Component: (await import('../booking/ConfirmPage')).ConfirmPage }) }],
      },
      {
        element: <RequireSignIn reason="account" />,
        children: [
          { path: 'account/profile', element: <ProfilePage /> },
          { path: 'account/addresses', element: <AddressesPage /> },
          { path: 'account/addresses/new', element: <AddressFormPage /> },
          { path: 'account/addresses/:addressId/edit', element: <AddressFormPage /> },
          { path: 'notifications', lazy: async () => { const { NotificationsPage } = await import('../notifications/NotificationsPage'); return { Component: () => <NotificationsPage side="customer" /> } } },
          { path: 'account/notifications', lazy: async () => { const { NotificationSettingsPage } = await import('../notifications/NotificationSettingsPage'); return { Component: () => <NotificationSettingsPage side="customer" /> } } },
          { path: 'account/reviews', lazy: async () => ({ Component: (await import('../reviews/MyReviewsPage')).MyReviewsPage }) },
        ],
      },
      {
        // A-04 works from either mode.
        element: <RequireSignIn reason="account" mode="any" />,
        children: [
          { path: 'account/roles', element: <ChooseRolePage /> },
          { path: 'account/cases', lazy: async () => ({ Component: (await import('../cases/MyCasesPage')).MyCasesPage }) },
          { path: 'cases/new', lazy: async () => ({ Component: (await import('../cases/NewCasePage')).NewCasePage }) },
          { path: 'cases/:caseId', lazy: async () => ({ Component: (await import('../cases/CaseDetailPage')).CaseDetailPage }) },
          { path: 'work-with-us', lazy: async () => ({ Component: (await import('../apply/WorkWithUsPage')).WorkWithUsPage }) },
        ],
      },
      { path: '*', element: <NotFoundPage /> },
    ],
  },
  {
    // Provider mode (D-076): its own menu; every page needs a provider role as the active role.
    path: 'work',
    element: <AppShell mode="provider" />,
    HydrateFallback: LoadingState,
    children: [
      {
        element: <RequireSignIn mode="provider" />,
        children: [
          { index: true, lazy: async () => ({ Component: (await import('../work/WorkHomePage')).WorkHomePage }) },
          { path: 'jobs', lazy: async () => ({ Component: (await import('../work/WorkJobsPage')).WorkJobsPage }) },
          { path: 'account', lazy: async () => ({ Component: (await import('../work/WorkAccountPage')).WorkAccountPage }) },
          { path: 'profile', lazy: async () => ({ Component: (await import('../work/profile/ProfilePage')).ProfilePage }) },
          { path: 'profile/services', lazy: async () => ({ Component: (await import('../work/profile/ServicesSettingsPage')).ServicesSettingsPage }) },
          { path: 'profile/areas', lazy: async () => ({ Component: (await import('../work/profile/AreasSettingsPage')).AreasSettingsPage }) },
          { path: 'profile/hours', lazy: async () => ({ Component: (await import('../work/profile/HoursSettingsPage')).HoursSettingsPage }) },
          { path: 'profile/days-off', lazy: async () => ({ Component: (await import('../work/profile/DaysOffPage')).DaysOffPage }) },
          { path: 'jobs/:bookingId', lazy: async () => ({ Component: (await import('../work/jobs/JobDetailPage')).JobDetailPage }) },
          { path: 'jobs/:bookingId/chat', lazy: async () => { const { ChatPage } = await import('../chat/ChatPage'); return { Component: () => <ChatPage side="provider" /> } } },
          { path: 'messages', lazy: async () => { const { MessagesPage } = await import('../chat/MessagesPage'); return { Component: () => <MessagesPage side="provider" /> } } },
          { path: 'jobs/:bookingId/price', lazy: async () => ({ Component: (await import('../work/jobs/QuoteFormPage')).BookingPricePage }) },
          { path: 'requests/:requestId', lazy: async () => ({ Component: (await import('../work/jobs/RequestDetailPage')).RequestDetailPage }) },
          { path: 'requests/:requestId/quote', lazy: async () => ({ Component: (await import('../work/jobs/QuoteFormPage')).RequestQuotePage }) },
          { path: 'jobs/:bookingId/submit', lazy: async () => ({ Component: (await import('../work/jobs/JobFormsPages')).SubmitWorkPage }) },
          { path: 'jobs/:bookingId/cancel', lazy: async () => ({ Component: (await import('../work/jobs/JobFormsPages')).CancelJobPage }) },
          { path: 'jobs/:bookingId/report', lazy: async () => ({ Component: (await import('../work/jobs/JobFormsPages')).ReportJobProblemPage }) },
          { path: 'jobs/:bookingId/flag', lazy: async () => ({ Component: (await import('../work/jobs/JobFormsPages')).FlagExtraWorkPage }) },
          { path: 'reviews', lazy: async () => ({ Component: (await import('../reviews/ReviewsReceivedPage')).ReviewsReceivedPage }) },
          { path: 'earnings', lazy: async () => ({ Component: (await import('../work/money/EarningsPage')).EarningsPage }) },
          { path: 'payouts', lazy: async () => ({ Component: (await import('../work/money/PayoutsPage')).PayoutsPage }) },
          { path: 'jobs/:bookingId/cash', lazy: async () => ({ Component: (await import('../work/money/RecordCashPage')).RecordCashPage }) },
          { path: 'notifications', lazy: async () => { const { NotificationsPage } = await import('../notifications/NotificationsPage'); return { Component: () => <NotificationsPage side="provider" /> } } },
          { path: 'account/notifications', lazy: async () => { const { NotificationSettingsPage } = await import('../notifications/NotificationSettingsPage'); return { Component: () => <NotificationSettingsPage side="provider" /> } } },
          { path: 'team', lazy: async () => ({ Component: (await import('../work/company/TeamPage')).TeamPage }) },
          { path: 'team/invite', lazy: async () => ({ Component: (await import('../work/company/InvitePage')).InvitePage }) },
          { path: 'jobs/:bookingId/assign', lazy: async () => ({ Component: (await import('../work/company/AssignPage')).AssignPage }) },
          { path: 'apply', lazy: async () => ({ Component: (await import('../apply/ApplicationPage')).ApplicationPage }) },
          { path: 'apply/:step', lazy: async () => ({ Component: (await import('../apply/ApplicationPage')).ApplicationStepPage }) },
          { path: '*', element: <NotFoundPage /> },
        ],
      },
    ],
  },
  {
    element: <FocusLayout />,
    HydrateFallback: LoadingState,
    children: [
      { path: 'welcome', element: <WelcomePage /> },
      { path: 'sign-in', element: <SignInPage /> },
      { path: 'sign-in/code', element: <CodePage /> },
      { path: 'complete-profile', element: <CompleteProfilePage /> },
      { path: 'account-status', element: <AccountStatusPage /> },
    ],
  },
]
