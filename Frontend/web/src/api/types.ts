import type { components } from './schema'

/** Request and response shapes generated from the API's Swagger document (`npm run api-types`). */
export type Schemas = components['schemas']
export type TokenBundle = Schemas['TokenBundle']
