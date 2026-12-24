import type { ReactNode } from 'react'
import type { RouteObject } from 'react-router'
import { RequirePermission, RequireSignIn } from '../auth/RequireStaff'
import { SetPasswordPage } from '../signin/SetPasswordPage'
import { SignInPage } from '../signin/SignInPage'
import { AdminShell } from './AdminShell'
import {
  CategoriesPage, Home, KycDetailPage, KycQueuePage, NotFound, PricingPage, ServiceFormPage, ServicesPage,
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
      { path: '*', element: <NotFound /> },
    ],
  },
]
