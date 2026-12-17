# Design System — Worker Marketplace

Version 0.2 · 2026-11-30 · Phase 1 (UI/UX design) — updated for D-029 · **APPROVED by owner (D-038)**
Applies to: customer web, provider web/company portal, admin/support web (React + Vite + TS) and the customer and
provider mobile apps (React Native + Expo, D-019). Tokens are defined once and shared by web and mobile.

Related: `SRS.md` v1.0, `USER_JOURNEYS.md`, `SCREEN_INVENTORY.md`, `SCREEN_SPECS_*.md`.

---

## 1. Design principles
1. **Trust is visible.** Show what has really been checked (verification labels), the price before commitment, and
   who did what in the booking timeline. Never use a badge or wording that claims more than was verified (FR-TRS-001).
2. **No surprise money.** Every amount the user will pay is shown with its breakdown before they confirm. Extra
   charges always appear as a quote to approve, never as a changed total.
3. **Works on a mid-range Android phone with weak data.** Mobile-first layouts from 360 px, light pages, compressed
   images, clear offline states, retry instead of silent failure (NFR-PERF, NFR-USE-002).
4. **Two languages, equal quality.** Every screen works in English and Nepali (Devanagari) without truncation or
   layout breaks (FR-LOC).
5. **One clear next action.** Each screen has a single primary action. Destructive actions are secondary and confirmed.
6. **Accessible by default.** WCAG 2.2 AA on web; screen-reader labels and 44 pt targets on mobile (NFR-ACC).

## 2. Design tokens
Token names are shared. Web exposes them as CSS custom properties (`--color-primary`); mobile as a TypeScript theme
object (`theme.color.primary`). Values below are the starting palette; brand colours change when the brand is
decided (OD-01) by editing tokens only.

### 2.1 Colour — light theme
Royal indigo with marigold (D-077, 2026-12-17; replaces the starting blue palette). Every text pair meets WCAG AA.
| Token | Value | Use |
|---|---|---|
| `color.primary` | `#3448C5` | Primary buttons, links, active navigation (7.3:1 on white) |
| `color.primaryHover` | `#2A3AA3` | Hover/pressed primary |
| `color.primarySubtle` | `#EEF1FF` | Selected rows, active menu pill, info backgrounds |
| `color.onPrimary` | `#FFFFFF` | Text/icons on primary and on the brand gradient |
| `color.accent` / `accentSubtle` | `#F59E0B` / `#FFF6E0` | Marigold highlights only: stars, brand mark, ticks (never text on white) |
| `gradient.brand` | `#3448C5 → #6D4BD8` | Home welcome band and brand mark only |
| `color.bg` | `#F5F6FB` | App background |
| `color.surface` | `#FFFFFF` | Cards, sheets, inputs |
| `color.border` | `#E3E6F0` | Card edges, dividers (decorative) |
| `color.borderStrong` | `#8A93AB` | Input and secondary-button edges (3:1, WCAG 1.4.11) |
| `color.text` | `#141A2E` | Body text (17:1 on surface) |
| `color.textMuted` | `#566079` | Secondary text (6.3:1 on surface) |
| `color.success` / `successSubtle` | `#157A47` / `#E6F5EC` | Completed, verified, paid |
| `color.warning` / `warningSubtle` | `#8F5200` / `#FFF4DE` | Pending action, expiring, attention |
| `color.danger` / `dangerSubtle` | `#B42330` / `#FDECEE` | Errors, cancel, dispute, destructive |
| `color.info` / `infoSubtle` | `#3448C5` / `#EEF1FF` | Neutral information |
| `color.focus` | `#3448C5` | 2 px focus ring + 2 px offset |
| `tint.1…6` | indigo, teal, amber, rose, sky, violet (soft background + dark letter, each ≥ 5.7:1) | Service tiles, in turn |

Radius: cards 12 px, large panels 18 px. Elevation: soft, indigo-tinted shadows.
Rules: status is never shown by colour alone. Every status chip has text and, where useful, an icon.
Dark theme: deferred (not MVP). Tokens are named by role so a dark theme can be added later.

### 2.2 Typography
| Token | Size / line height | Weight | Use |
|---|---|---|---|
| `font.display` | 28 / 36 | 700 | Page titles on desktop, hero on home |
| `font.h1` | 22 / 30 | 700 | Screen titles |
| `font.h2` | 18 / 26 | 600 | Section titles |
| `font.body` | 16 / 24 | 400 | Default text, inputs |
| `font.bodyStrong` | 16 / 24 | 600 | Amounts, emphasis |
| `font.small` | 14 / 20 | 400 | Helper text, metadata |
| `font.caption` | 12 / 16 | 500 | Chip labels, timestamps (never for essential info) |

- Font families: **Noto Sans** (Latin) + **Noto Sans Devanagari** (Nepali), fallback `system-ui`. Both are free (OFL)
  and visually matched. Devanagari text uses +2 px line height compared to Latin at the same size.
- Minimum body size 16 px on mobile web (prevents iOS zoom on input focus).
- Amounts use tabular numbers.
- Text must reflow to 200% zoom (web) and respect the OS font scale up to 1.3× (mobile) without clipping.

### 2.3 Spacing, radius, elevation
- Spacing scale (4 px base): `space.1`=4, `2`=8, `3`=12, `4`=16, `5`=20, `6`=24, `8`=32, `10`=40, `12`=48.
- Page side padding: 16 px mobile, 24 px tablet, 32 px desktop.
- Radius: `radius.sm`=6 (inputs, chips), `radius.md`=10 (cards, buttons), `radius.lg`=16 (sheets, dialogs), `radius.full` (avatars).
- Elevation: `elevation.0` flat with border; `elevation.1` cards (0 1 2 rgba(16,24,40,.06)); `elevation.2` sheets/menus; `elevation.3` dialogs.

### 2.4 Breakpoints and layout
| Name | Width | Layout |
|---|---|---|
| `sm` | 360–599 | Single column; bottom navigation (customer/provider web + apps) |
| `md` | 600–1023 | Single column, wider cards; two-column forms where helpful |
| `lg` | 1024–1439 | Customer/provider: top nav + content max 1120 px. Admin: left sidebar + content |
| `xl` | ≥ 1440 | Same as `lg`; admin tables may show more columns |

Admin/support portal is designed for `lg`+ but must stay usable (read-only friendly) at `md`.

### 2.5 Iconography and imagery
- One outline icon set (e.g. Lucide on web, `lucide-react-native` on mobile) at 20/24 px.
- Category icons are admin-uploaded images (FR-CAT-002) with a default icon fallback.
- Provider photos: square, shown in circle avatars; initials avatar when missing.
- Decorative images have empty alt text; informative images have descriptive alt text.

### 2.6 Motion
- 150–250 ms ease-out for transitions. No motion that carries meaning on its own.
- Respect "reduce motion" settings: disable non-essential animation.

## 3. Components
Each component lists required states. Every interactive component has default, hover (web), pressed, focus,
disabled and loading states unless noted.

| Component | Variants / notes |
|---|---|
| **Button** | Primary, Secondary (outline), Tertiary (text), Danger. Sizes M (44 px high) and S (36 px, desktop only). Loading shows a spinner and keeps width; disabled has a reason available via helper text, not just greyed out. Full width on mobile for primary actions. |
| **Icon button** | Always has an accessible label. Min target 44×44. |
| **Text input** | Label above (never placeholder-only), helper text, error text, character counter where limited. Error state: red border + icon + message below, linked with `aria-describedby`. |
| **Phone input** | Fixed `+977` prefix; accepts 10-digit Nepal mobile numbers starting with 97/98; shows formatted `98XX-XXX-XXX`. |
| **OTP input** | 6 boxes (single input underneath for paste/autofill: `autocomplete="one-time-code"`). Resend timer. Attempts-left message after a wrong entry. |
| **Select / Combobox** | Searchable for long lists (areas, wards). Works with keyboard. |
| **Area picker** | District → Municipality → Ward cascade with search; shows only admin-enabled areas (FR-CUS-003). |
| **Date & slot picker** | Next 14 days as day chips, then time slots grid showing available/unavailable. Nepali mode shows BS date with AD below (D-024). |
| **Checkbox, Radio, Switch** | Label clickable; switch used only for immediate on/off settings (e.g. off-duty). |
| **Photo uploader** | Camera (mobile) or file picker; client-side compression to ≤ 1600 px longest side, JPEG ~80%; per-file progress, retry, remove; type/size limits shown up front. |
| **Document uploader** | Like photo uploader plus document type label, front/back slots, privacy note (“Only verification staff can see this”). Never shows a public preview URL. |
| **Card** | Base surface with optional header/actions. Clickable cards have a single link target. |
| **Provider card** | Avatar, display name (first name + last initial, or company trade name), provider type tag, verification labels, rating (★ 4.6 · 23 reviews; "New" if < 3 reviews — D-022), completed jobs, price/rate, next availability, primary action "Select". |
| **Service card / Category tile** | Icon, name, short description or "From Rs. X". |
| **Verification label** | Small chip with icon + text: "Phone verified", "ID verified", "Business verified", "Skill checked". Tap/hover opens a sheet explaining exactly what was checked. Never shown for "document uploaded" (FR-TRS-001). |
| **Status chip** | Booking/KYC/payment/dispute status with colour + text (mapping in §4). |
| **Price summary** | Line items, visit fee, discount, total (bold); notes like "Pay after the work is done" (D-010); cancellation terms link. |
| **Quote view** | Version label (v1, v2…), status, line items table (labour/materials/travel/other), discount, total, validity date, terms; "Changed from v1" highlights on revisions. |
| **Timeline** | Vertical list of status history entries: time (Kathmandu), action, actor role; current step highlighted. |
| **OTP display (customer side)** | Large 6-digit code with purpose title ("Arrival code" / "Completion code"), expiry countdown, "Only share when the worker is with you". |
| **List / Table** | Mobile: list rows. Admin desktop: data table with sort, filters, pagination (page size 20/50), sticky header, row click → detail. |
| **Tabs, Segmented control** | Max 4 tabs on mobile. |
| **Bottom navigation** | Customer: Home, Bookings, Messages, Account. Provider: Jobs, Schedule, Earnings, Account. |
| **Top app bar** | Title, back, optional action. |
| **Admin sidebar** | Grouped: Overview, Verification, Catalog, Bookings, Disputes & Cases, Payments (incl. Payouts & settlements), Users, Trust & Safety (fraud flags, review moderation), Reports, Audit, Staff, Settings. Items hidden when the admin lacks the permission (and the API still enforces it). |
| **Dialog** | For confirmations and destructive actions; focus trapped; Esc closes (web). |
| **Bottom sheet** | Mobile alternative to dialogs and filter panels. |
| **Toast / Snackbar** | Short success/info messages, 4 s, never the only place an error is reported. |
| **Banner** | Persistent page-level info/warning/error (e.g. offline, account restricted, application changes requested). |
| **Empty state** | Illustration/icon, one-line explanation, primary action when one exists. |
| **Skeleton loader** | Matches final layout; used for first load. Spinners only for in-place actions. |
| **Error state** | Plain-language message, what the user can do, Retry button, support link; shows error reference ID (correlation ID) in small text. |
| **Offline indicator** | Banner "You're offline. Showing saved information." Actions that need the network are disabled with a reason. |
| **Rating input** | 5 stars, keyboard and screen-reader operable ("3 of 5 stars"). |
| **Chat** | Message list with day separators, text + photo, sending/sent/failed states, report message action. |
| **Language switcher** | "English / नेपाली" — available on welcome, account and app bar menu. |
| **Money** | `Rs. 1,500` (English) / `रु. १,५००` (Nepali digits in Nepali mode). Always 2-decimal internally; shown without decimals when whole. |
| **Date/time** | Kathmandu time. English: `Tue, 2 Dec 2026 · 2:30 PM`. Nepali: `मंगलबार, १६ मंसिर २०८३ · दिउँसो २:३०` + AD in small text (D-024). Relative time ("5 min ago") only for recent messages/notifications. |

## 4. Status presentation
| Booking status (API) | Customer label | Provider label | Chip colour |
|---|---|---|---|
| Requested | Waiting for provider | New request — respond by {time} | warning |
| Assigned | Provider found | Assigned to {member} | info |
| Accepted | Confirmed | Confirmed | info |
| WorkerEnRoute | On the way | On the way | info |
| Arrived | Provider arrived | Arrived | info |
| Inspection | Inspecting | Inspecting | info |
| QuotationPending | Quote to review | Waiting for customer approval | warning |
| QuotationApproved | Quote approved | Quote approved — start work | info |
| InProgress | Work in progress | In progress | info |
| WorkSubmitted | Check and confirm | Waiting for customer confirmation | warning |
| Completed | Completed | Completed | success |
| Disputed | Problem reported | Problem reported | danger |
| Cancelled | Cancelled | Cancelled | neutral (border) |
| Refunded | Refunded | Refunded | neutral |

KYC: Draft (neutral), Submitted / UnderReview (info), ChangesRequested (warning), Approved (success), Rejected (danger), Suspended (danger).
Payment: Pending (warning), Paid / Verified (success), Failed (danger), Refunded (neutral), Cash mismatch (warning).
Dispute: Open, UnderReview, AwaitingInformation (warning), Resolved (success), Rejected (neutral).

Job request (customer label / provider label / colour):
| Status | Customer | Provider | Chip |
|---|---|---|---|
| Open | Waiting for quotes | New request — quote by {time} | warning |
| QuotesReceived | {n} quotes to compare | Quote sent | info |
| Booked | Provider chosen | Selected / Not selected | success / neutral |
| Expired | Expired — no provider chosen | Expired | neutral |
| Cancelled | Cancelled | Cancelled by customer | neutral |

Quote version: Submitted (info), Selected (info), Not selected (neutral), Approved (success), Rejected (danger),
Expired (neutral), Superseded — "replaced by v{n}" (neutral), Withdrawn (neutral).

## 5. Patterns

### 5.1 Forms and validation
- Validate on blur and on submit; never block typing. Server errors map to the field when the API returns a field
  name; otherwise show a form-level error banner at the top and move focus to it.
- Required fields marked "(required)" in text, not only with `*`.
- Keep entered data when an error happens; never clear a form on failure.
- Long forms (provider onboarding) are split into steps with a progress indicator ("Step 2 of 6") and save as draft
  after each step.

### 5.2 Loading, empty, error, offline (required on every screen — NFR-USE-002)
| State | Pattern |
|---|---|
| Loading (first) | Skeleton of the final layout |
| Loading (action) | Button spinner, disable repeat submit; idempotency key sent (NFR-REL-001) |
| Empty | Empty state with explanation + next action |
| Error (recoverable) | Error state with Retry and correlation ID |
| Error (permission 403) | "You don't have access to this" + go home; never reveal whether a record exists |
| Not found (404) | "We couldn't find this" + go back |
| Conflict (409) | Explain what changed ("This job was already accepted by another provider") + refresh |
| Offline | Banner; cached read-only data where available; queued actions are **not** used for money or status changes |
| Session expired | Silent refresh; if refresh fails → login, then return to the same screen |

### 5.3 Confirmations
Confirmation dialog required for: submit booking, accept/reject job, submit quote, approve quote, cancel booking,
confirm completion, report a problem, record cash received, admin approve/reject/restrict/refund/resolve.
Dialogs restate the consequence and the amount, e.g. "Approve quote v2 for Rs. 2,300? The provider can start work."
Reasons are required (picker + optional text) for cancel, reject, KYC reject/changes requested, restrict, refund, dispute resolution.

### 5.4 Trust indicators (where they appear)
- Search results and provider profile: verification labels, rating with count, completed jobs, member since.
- Booking review screen: "Pay after the work is done", cancellation terms, visit fee.
- Booking detail: timeline, arrival/completion codes, quote versions with approvals.
- Chat: "Phone numbers are shared while this booking is active" notice (D-017).
- Never show: provider phone/address before acceptance, documents, internal flags, complaint counts.

### 5.5 Notifications
- In-app notification list with unread dot; tap → deep link to the related screen.
- Push copy: short, no personal data beyond first name and service (lock-screen safe).

### 5.6 Navigation map
- **Customer (web + app):** Home · Bookings · Messages · Account. Booking flow is a stack (service → details →
  providers → review → confirmation). Quote request flow is a stack (form → request status → compare → approve).
- **Provider (web + app):** Jobs (inbox/today) · Schedule (availability) · Earnings · Account (profile, services,
  areas, documents, reviews). Company admins additionally see **Company** (members, company jobs, reports) on web.
- **Admin/support (web):** sidebar (§3). Support agents only see Cases and limited Booking view.

### 5.7 Reason lists (default copy; admin-editable in AD-15)
| List | Reasons |
|---|---|
| Customer cancel | Changed my mind · Found someone else · Booked by mistake · Wrong time/date · Provider asked me to cancel · Other |
| Provider reject | Not available at that time · Outside my service area · Job not in my skills · Price not suitable · Other |
| Provider cancel | Emergency/illness · Transport problem · Customer unreachable · Unsafe location · Other |
| Problem report / complaint | Work not completed · Poor quality · Charged more than agreed · No-show · Damage to property · Rude or unsafe behaviour · Payment issue · Other |
| Contact support (no booking) | Account or login · Verification · Payments/payouts · Other |
| KYC changes requested / rejected | Document unclear · Document expired · Name/details don't match · Selfie doesn't match ID · Under 18 · Duplicate account · Other |
"Other" always requires text. Reason codes are stable IDs; labels are translated.

## 6. Localisation rules
- All UI strings come from translation files (`en`, `ne`); no hard-coded text. Keys are namespaced by screen
  (`booking.review.title`).
- Allow 30–40% extra width for Nepali text; avoid fixed-width buttons; truncate only names, with full text on tap/hover.
- Numbers: Devanagari digits in Nepali mode for display; inputs accept both digit sets.
- Catalog names show the user's language, falling back to English (FR-LOC-002).
- Admin portal English only (D-026).

## 7. Accessibility checklist (per screen)
- Logical heading order; one `h1`.
- All inputs labelled; errors announced (`aria-live="polite"`).
- Keyboard: all actions reachable, visible focus, no traps except dialogs.
- Contrast ≥ 4.5:1 text, ≥ 3:1 UI components and focus ring.
- Touch targets ≥ 44×44.
- Status changes announced (e.g. "Booking confirmed").
- Timeouts (OTP, response windows) show remaining time in text, not only a countdown animation.

## 8. Copy tone
Plain, polite, short. Address users as "you". Use "provider" in customer screens only when the provider type is
unknown; otherwise the provider's name. Avoid legal jargon in the UI; link to full terms. Examples:
- Good: "No extra charge without your approval."
- Avoid: "Additional charges may apply subject to terms."

## 9. Screen specification template
Every screen in `SCREEN_SPECS_*.md` uses this structure:

```
### <ID> <Screen name>
- **Purpose:** one sentence.
- **Roles / channel:** who sees it; W, M or W/M.
- **Entry points:** where users come from (screens, notifications, deep links).
- **Layout & components:** ordered list of regions and design-system components.
- **Data shown:** fields, with source (API resource) and formatting.
- **Actions:** each action → result/next screen; confirmation and reason rules.
- **Validation:** field rules and server rules surfaced here.
- **States:** loading, empty, error, offline, plus screen-specific ones (e.g. expired, conflict).
- **Permissions & privacy:** what is hidden/visible per role; server enforcement note.
- **API (draft):** endpoints this screen needs (final contract in M03).
- **Requirements:** FR/NFR/D IDs covered.
```
