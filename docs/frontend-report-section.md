# Frontend (MVC, Identity, screens) — Adam Benikhlef

## Role and scope
I built the presentation layer: the ASP.NET Core MVC application, ASP.NET Identity login and registration, the JWT
hand-off to the WebAPI, and every patient and clinic-coordinator screen.

## How the MVC app talks to the API
1. The user signs in with ASP.NET Identity (cookie). Roles: `Patient`, `Admin`.
2. For every API call, `ApiBearerTokenHandler` mints a short-lived HS256 JWT (`sub` = Identity user id,
   `role` = Patient/Admin, issuer `MedicalAppointmentSystem.Mvc`, audience `MedicalAppointmentSystem.Api`) with the
   shared `Jwt:Key`, and adds `Authorization: Bearer <token>`. The token stays on the server; the browser only has the
   Identity cookie.
3. `MedicalApiClient` (typed `HttpClient`) wraps every endpoint and turns API errors (ProblemDetails, validation
   errors, unreachable API) into one readable message, shown to the user in a banner.

The MVC app never decides whether a booking is allowed: conflict detection stays in the API's `BookingService`, so the
UI simply shows the API's 409 message (e.g. overlapping appointment, slot already taken).

## Building on the DevOps setup
The DevOps work (Google sign-in, Docker, Azure Web Deploy, user-secrets) had been pushed to `main`, a history separate
from the backend on `master`. I carried it into the MVC project on `master`: the Dockerfile, `.dockerignore`, Azure
publish profile and user-secrets id as they were; Google sign-in moved onto ASP.NET Identity as an external login, so a
Google user gets an Identity id and the `Patient` role, which the API's JWT needs. The empty `MedicalContext` and its
empty migration were replaced by the Identity `ApplicationDbContext`, since all clinic data lives in the API's database.
Because both apps share one database and start together, the MVC app waits for the API to create it before running its
own migration (otherwise the two raced and one crashed on a fresh database).

## Screens
- **Patient:** browse free slots grouped by day, filtered by specialty and date; book with a confirmation; *My
  appointments* with upcoming visits (cancel) and history (completed/cancelled).
- **Clinic coordinator (Admin area):** all bookings with practitioner/date/status filters, showing the patient's e-mail
  (looked up in Identity) and a cancel button; clinical services (add, rename, delete; deleting a service in use is
  refused by the API); practitioners (list, add); availability (add a slot with doctor/date/time/duration, remove free
  slots; overlapping slots are refused by the API).
- **Security in the UI:** `[Authorize(Roles = ...)]` on every controller (the API re-checks everything), anti-forgery
  tokens on every POST, patients cannot open admin pages (Access denied), admins have no booking button, public
  registration always creates a Patient.

## Manual test run (local, API + MVC + LocalDB)
Patient: sign in, filter Dermatology on a date, book a slot (booked slot disappears from the list), book an overlapping
slot with another doctor (409 message shown), cancel (moves to history), open `/Admin/...` (Access denied).
Admin: see all bookings with patient e-mails, filter by status, cancel a booking, add/rename a service, delete a service
in use (refused), add a practitioner, add a slot, add an overlapping slot (refused), remove a free slot.
New user: register → signed in as Patient. Backend test suite still passes (35/35).

## Known limitations
Times are shown and entered in UTC (the API stores UTC and has no clinic time zone yet). There is no screen listing
booked slots for deletion: the API only exposes free slots, and a booked slot must be cancelled first anyway.

## AI disclosure (frontend)
Claude (Anthropic) helped write the frontend code (Identity setup and migration, JWT handler, API client, controllers,
views and styles) and this section. I decided the scope and screens, tested the flows, and reviewed the result.
