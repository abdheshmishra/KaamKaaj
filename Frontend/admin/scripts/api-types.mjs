// Regenerates src/api/schema.d.ts from the running API's Swagger document (Development only). Same as the customer web app..
// Usage: start the API (dotnet run --project Backend/src/WorkerMarketplace.API), then `npm run api-types`.
// openapi-typescript is run through npx with TypeScript 5 because it does not support TypeScript 7 yet.
import { execFileSync } from 'node:child_process'

const url = process.env.WM_API_URL ?? 'http://localhost:5080'
execFileSync(
  'npx',
  ['-y', '-p', 'openapi-typescript@7', '-p', 'typescript@5', 'openapi-typescript',
    `${url}/swagger/v1/swagger.json`, '-o', 'src/api/schema.d.ts'],
  { stdio: 'inherit', shell: process.platform === 'win32' },
)
