# Mobile apps (Phase 7)

One Expo code base that builds two store apps: the **customer app** ("Worker Marketplace") and the **provider app**
("WM Provider"). Plan and tools: D-086 in `Documentation/00_Project_Baseline/DECISIONS.md`.
How to run it with the API: `Documentation/07_Deployment/ENVIRONMENT_SETUP.md` → "Mobile apps".

| Command | What it does |
|---|---|
| `npm start` / `npm run customer` | Expo development server for the customer app (scan the QR code with Expo Go, or press `w` for the browser) |
| `npm run provider` | The same for the provider app (`APP_VARIANT=provider`) |
| `npm run web` | Customer app in the browser on http://localhost:8081 — quick looks only; the phone is the real target |
| `npm test` | Unit and screen tests (jest-expo + React Native Testing Library) |
| `npm run typecheck` | TypeScript check |
| `npm run lint` | Code checks (oxlint, same rules as the website) |

Add packages with `npx expo install <name>` so the version matches the Expo SDK.

## Settings
- `.env.local` (not in Git), see `.env.example`: `EXPO_PUBLIC_API_URL` = where the phone reaches the API. Without it the
  app uses `http://10.0.2.2:5080` on the Android emulator and `http://localhost:5080` elsewhere. On a real phone use
  the PC's network address, e.g. `http://192.168.1.20:5080`. `EXPO_PUBLIC_WEB_URL` (optional) is the website link
  shown to people who are not providers yet.
- Nothing secret goes in `EXPO_PUBLIC_*` values: they are built into the app.
- Store builds: `WM_RELEASE=1` (https addresses required), `WM_VERSION_CODE`, and the upload key from `WM_UPLOAD_*`
  outside Git (`plugins/with-release-signing.js`; EAS profiles in `eas.json`). Steps: `Documentation/07_Deployment/DEPLOYMENT_GUIDE.md` 3.3.

## Where things are
- `app.config.ts` — app name, id and link scheme per variant.
- `src/theme.ts` — colours, spacing and fonts; mirrors the website's `tokens.css` (a test compares them).
- `src/i18n/` — English and Nepali text (same keys; most groups copied from the website).
- `src/api/` — API calls. The refresh token is kept in the phone's secure storage (Keychain / Keystore); the access
  token only in memory. `client.ts` renews it once on a 401 and when the app comes back to the front.
- `src/app/` — screens (Expo Router: one file per screen). `(customer)` and `(provider)` hold each app's tabs.
  Only screens go here — tests live in `src/test` or next to the code they check.
- `src/components/` — shared pieces (text, buttons, fields, cards, loading / error / empty / offline states).
