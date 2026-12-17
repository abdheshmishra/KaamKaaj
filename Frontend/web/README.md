# Customer web app (Phase 5)

React + Vite + TypeScript. Plan and tools: D-067 (accepted, D-068) in `Documentation/00_Project_Baseline/DECISIONS.md`.
How to run it with the API: `Documentation/07_Deployment/ENVIRONMENT_SETUP.md` → "Customer web app".

| Command | What it does |
|---|---|
| `npm run dev` | Development server on http://localhost:5173; `/api` is forwarded to the API on port 5080 |
| `npm test` | Unit and screen tests (Vitest + React Testing Library) |
| `npm run lint` | Code checks (oxlint) |
| `npm run build` | Type check and production build into `dist/` |
| `npm run api-types` | Regenerates `src/api/schema.d.ts` from the running API's Swagger document |
| `npm run e2e` | End-to-end checks in a real browser (Playwright) against the real API and the dev database |

## End-to-end checks (`e2e/`, step 5.8)
- First time on a PC: `npx playwright install chromium` (downloads the test browser; about 1 GB on disk).
- Needs SQL Server with the dev sample data (`seed-dev-data`). Playwright starts the API and the web app itself if
  they are not running already.
- Uses the dev customer +9779800000151 and the sample workers (Sita, Hari, Maya); codes come from the dev SMS file.
  Sign-ins are kept in `e2e/.auth` (not in Git) because the API sends at most 5 codes per number per hour.
- What runs: a full fixed-price booking (search → send → provider steps through the API → arrival code → confirm →
  review); every customer screen at phone, tablet and desktop size; loading, error, offline and empty states;
  permission checks against the API. Pictures of every screen go to `e2e/.screens`, failures to `e2e/.results`
  and `e2e/.report` (`npx playwright show-report e2e/.report`).
- Each run adds one completed booking and a review to the dev database (marked "E2E check").

## Where things are
- `src/styles/tokens.css` — design tokens from DESIGN_SYSTEM §2 (colours, type, spacing). Change brand colours here only.
- `src/i18n/` — English and Nepali text (`en.json`, `ne.json`, same keys; a test checks this). No text in components.
- `src/api/client.ts` — every API call: adds the access token, refreshes it once on 401, turns errors into `ApiError`
  (with `code` and the `traceId` reference support asks for), sends `Idempotency-Key` for money/status actions.
- `src/api/session.ts` — the signed-in state. The access token is kept in memory only; the refresh token is an
  HttpOnly cookie set by the API that JavaScript can never read.
- `src/components/States.tsx` — loading, empty, error (403 / 404 / other) and offline states every screen uses.
- `src/app/` — layout (bottom navigation on phones and tablets, top navigation from 1024 px) and routes.
