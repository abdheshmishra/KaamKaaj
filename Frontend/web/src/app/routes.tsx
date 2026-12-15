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
import { BookingsPage } from '../pages/BookingsPage'
import { HomePage } from '../pages/HomePage'
import { NotFoundPage } from '../pages/NotFoundPage'
import { AppShell } from './AppShell'
import { FocusLayout } from './FocusLayout'

export const routes: RouteObject[] = [
  {
    element: <AppShell />,
    children: [
      { index: true, element: <HomePage /> },
      { path: 'account', element: <AccountPage /> },
      { path: 'help', element: <HelpPage /> },
      { path: 'help/:topic', element: <HelpPage /> },
      {
        element: <RequireSignIn reason="bookings" />,
        children: [{ path: 'bookings', element: <BookingsPage /> }],
      },
      {
        element: <RequireSignIn reason="account" />,
        children: [
          { path: 'account/profile', element: <ProfilePage /> },
          { path: 'account/addresses', element: <AddressesPage /> },
          { path: 'account/addresses/new', element: <AddressFormPage /> },
          { path: 'account/addresses/:addressId/edit', element: <AddressFormPage /> },
          { path: 'account/roles', element: <ChooseRolePage /> },
        ],
      },
      { path: '*', element: <NotFoundPage /> },
    ],
  },
  {
    element: <FocusLayout />,
    children: [
      { path: 'welcome', element: <WelcomePage /> },
      { path: 'sign-in', element: <SignInPage /> },
      { path: 'sign-in/code', element: <CodePage /> },
      { path: 'complete-profile', element: <CompleteProfilePage /> },
      { path: 'account-status', element: <AccountStatusPage /> },
    ],
  },
]
