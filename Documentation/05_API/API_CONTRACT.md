# API_CONTRACT — Worker Marketplace

Status: **NOT STARTED** (Phase 1 / M03). Endpoint inventory only — not a finished contract.
Before implementation each endpoint needs: DTOs, status codes, policy, validation, error codes,
idempotency and test cases.

## Conventions
- Base route `/api/v1/`. JSON. OpenAPI/Swagger.
- Request/response DTOs; never expose entities.
- Consistent error envelope (to be defined, e.g. RFC 7807 ProblemDetails + `code`).
- Pagination + filtering on list endpoints.
- Policy-based authorization enforced server-side.
- `Idempotency-Key` header for payment and booking-mutating operations.

## Endpoint inventory (draft)
| Area | Endpoints |
|---|---|
| Auth | POST /auth/register · POST /auth/send-otp · POST /auth/verify-otp · POST /auth/refresh · POST /auth/logout · GET /auth/me |
| Catalog | GET /services/categories · GET /services · GET /services/{id} |
| Workers | POST /workers/register · POST /workers/documents · GET /workers/search · GET /workers/{id} · PUT /workers/availability |
| Bookings | POST /bookings · GET /bookings/{id} · POST /bookings/{id}/accept · POST /bookings/{id}/quotes · POST /bookings/{id}/quotes/{quoteId}/approve · POST /bookings/{id}/complete-request · POST /bookings/{id}/complete · POST /bookings/{id}/cancel |
| Payments | POST /payments/initiate · POST /payments/verify · POST /payments/webhook/{provider} · GET /payments/{id} · GET /workers/earnings |
| Support/admin | GET /admin/dashboard · GET /admin/workers/pending · POST /admin/workers/{id}/approve · GET /admin/disputes · POST /admin/disputes/{id}/resolve |

## SignalR events
_To be defined._
