# Admin website (Phase 10)

The staff console: React + Vite + TypeScript, the same stack and look as `Frontend/web` (D-067, D-077). Plan: D-114;
this site: D-120 in `Documentation/00_Project_Baseline/DECISIONS.md`. English only (D-026).
How to run it with the API: `Documentation/07_Deployment/ENVIRONMENT_SETUP.md` → "Admin website".

| Command | What it does |
|---|---|
| `npm run dev` | Development server on http://localhost:5174; `/api` is forwarded to the API on port 5080 |
| `npm test` | Unit and screen tests (Vitest + React Testing Library) |
| `npm run lint` | Code checks (oxlint) |
| `npm run build` | Type check and production build into `dist/` |
| `npm run api-types` | Regenerates `src/api/schema.d.ts` from the running API's Swagger document |
| `npm run e2e` | Browser checks (Playwright, `e2e/`) against the real API and the dev database — see below |

## Browser checks (step 10.9, D-123)
Every screen at desktop and tablet size, the loading / error / offline / no-access states, and three staff flows (a
KYC approval of a new applicant, a dispute resolution, a restriction with its audit row). They need SQL Server with the
dev sample data and an active staff account with every permission. Give its sign-in only in the shell:

```bash
export WM_ADMIN_EMAIL=… WM_ADMIN_PASSWORD=…   # never in a file in Git
npm run e2e
```

Playwright starts the API and this site if they are not running. The sign-in is saved in `e2e/.auth/` (not in Git) and
reused while it works; staff codes are limited to one a minute. Each run leaves a little test data (KI-054).

## Screens (step 10.8)
- `/sign-in` — staff sign-in (A-05): work email + password, then the code sent to the staff member's phone.
- `/password/:token` — set or reset the password from the emailed link (never signs anyone in).
- `/` — dashboard (AD-01) for `dashboard.view`; otherwise the first screen the person may open.
- `/kyc`, `/kyc/:id` — verification queue and decision (AD-02, AD-03), `kyc.review`.
- `/catalog/categories`, `/catalog/services`, `/catalog/services/new`, `/catalog/services/:id` — catalog (AD-04, AD-05),
  `catalog.manage`.
- `/catalog/pricing` — price ranges, fees and commission (AD-06), `pricing.manage`.
- `/people/users`, `/people/users/:id`, `/people/providers`, `/people/providers/:id` — users, providers and companies (AD-07), `users.view`.
- `/bookings`, `/bookings/:id` — bookings (AD-08), `bookings.view`.
- `/cases`, `/cases/:id` — case queue and case page (AD-09…AD-11), `disputes.view`.
- `/trust/flags`, `/trust/flags/:id` — fraud flags (AD-12), `fraud.manage`; `/trust/reviews` — reviews (AD-18), `reviews.moderate`.
- `/support/cases`, `/support/cases/:id` — the support agent's own cases (SP-01, SP-02), `cases.assigned`.
- `/money/payments` (tabs: payments, reconciliation, refunds), `/money/payments/:id`, `/money/refunds/:id` — payments,
  reconciliation and refunds (AD-17, AD-11), `payments.view`; actions need `payments.reconcile` / `refunds.approve`.
- `/money/payouts` (tabs: runs, provider balances, cash commission, payout accounts), `/money/payouts/runs/:id`,
  `/money/payouts/providers/:id` — payouts (AD-19), `payments.view`; actions and account review need `payouts.manage`.
- `/reports` — the seven reports with CSV download (AD-13), `reports.view`.
- `/audit` — audit log (AD-14), `audit.view`.
- `/settings` (tabs: system settings, areas, reason lists) — AD-15, `settings.manage`.
- `/staff`, `/staff/new`, `/staff/:id` — staff and permissions (AD-16), `staff.manage`.
- Dialog reason pickers read the server's lists through `useReasons(listCode)` (`src/components/useReasons.ts`).

## Where things are
- `src/app/navigation.ts` — the sidebar: each entry names the permission it needs. A screen opened by address without
  it shows "You don't have access to this" (`RequirePermission` in `src/auth/RequireStaff.tsx`). The API checks again.
- `src/app/pages.tsx` — every screen is loaded on first use (lazy); the thin bar at the top shows loading and saving.
- `src/components/SensitiveDialog.tsx` — the dialog for every sensitive action: consequence, reason list and text
  (10–1000 characters), the "This action is logged…" notice, one `Idempotency-Key` per opening, and "Reload" when the
  record changed (409 / 412). Pass the record's ETag; the API client sends it as `If-Match`.
- `src/components/DataTable.tsx` — sticky header, sorting, row opens the detail, 20 / 50 rows per page.
- `src/components/States.tsx` — loading, empty, error (403 / 404 / other with the reference), offline banner.
- `src/api/client.ts` — every API call (token, one refresh on 401, `ApiError`, `If-Match`, `Idempotency-Key`).

## Sign-in cookie in development
The admin and customer sites both run on `localhost`, and browsers share cookies between ports. So the dev server
renames the API's refresh cookie to `rt_admin` on the way out and back to `rt` on the way in (`vite.config.ts`), so
signing in here never signs you out of the customer site. In production the admin site has its own host, so no
renaming is needed there.
