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

## Where things are
- `src/styles/tokens.css` — design tokens from DESIGN_SYSTEM §2 (colours, type, spacing). Change brand colours here only.
- `src/i18n/` — English and Nepali text (`en.json`, `ne.json`, same keys; a test checks this). No text in components.
- `src/api/client.ts` — every API call: adds the access token, refreshes it once on 401, turns errors into `ApiError`
  (with `code` and the `traceId` reference support asks for), sends `Idempotency-Key` for money/status actions.
- `src/api/session.ts` — the signed-in state. The access token is kept in memory only; the refresh token is an
  HttpOnly cookie set by the API that JavaScript can never read.
- `src/components/States.tsx` — loading, empty, error (403 / 404 / other) and offline states every screen uses.
- `src/app/` — layout (bottom navigation on phones and tablets, top navigation from 1024 px) and routes.
