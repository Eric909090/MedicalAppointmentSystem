# Backend (WebAPI, database, tests) — Elias Larhdaf

## Role and scope
I built the backend layer: the ASP.NET Core WebAPI, the EF Core data model and migration, JWT validation, the booking
conflict-detection logic, the admin endpoints, and the automated tests. (Originally planned for Eric; we swapped roles
with Eric, who took DevOps & Docs.)

## Architecture
MVC app → (HTTPS + JWT) → WebAPI → EF Core → SQL Server / Azure SQL. The MVC app owns screens and ASP.NET Identity login;
the WebAPI owns every business rule, so any client is protected the same way. Controllers stay thin and call two services:
`BookingService` (patient flow) and `AdminService` (catalog and availability management).

## Data model
`Specialty` (clinical service) 1—* `Doctor` 1—* `Slot` (30-min block, UTC) 1—* `Appointment` (status Booked/Cancelled).
An appointment copies its doctor, start and end from the slot so the database itself can enforce uniqueness.
Foreign keys use `Restrict` so history is never deleted by accident.

## Authentication and authorization
The API validates a signed HS256 JWT (signature, issuer, audience, expiry) with claims `sub` (Identity user id) and
`role` (`Patient` or `Admin`). The key comes from configuration (user-secrets locally, Azure Key Vault in the cloud); the
app refuses to start without a key of at least 32 characters. Rules: patients book and cancel their own appointments;
admins manage services, doctors, slots, see all appointments and can cancel any; admins cannot book as patients.

## Conflict detection (`BookingService`)
| Rule | Result |
|---|---|
| Slot does not exist | 404 |
| Slot starts in the past | 400 |
| Doctor's slot already has an active appointment (same slot/doctor) | 409 |
| Patient already has an active appointment overlapping in time (any doctor) | 409 |
| Two requests race past the checks | unique index rejects the loser → 409 |
Back-to-back slots (one ends when the next starts) are allowed. A cancelled appointment frees the slot, so it can be rebooked.

**Safety net in the database:** a filtered unique index on `Appointments (DoctorId, Start) WHERE Status = Booked`. It makes
double-booking impossible even under concurrency, while still allowing re-booking after a cancellation.

## Endpoints
See the table in the repository README (patient: specialties, slots, book, mine, cancel; admin: appointments, services,
doctors, slots). Errors use standard HTTP codes with ProblemDetails (400, 401, 403, 404, 409).

## Testing
35 automated xUnit tests, all passing, run on an in-memory SQLite database (a real relational engine, so the unique indexes
really fire) and through the real HTTP pipeline with `WebApplicationFactory`:
- Booking and conflict rules: free slot, unknown slot, past slot, slot taken, same patient twice, overlap with another doctor,
  back-to-back slots, rebook after cancel.
- Database safety net: duplicate active appointment rejected; cancelled + new booking allowed.
- Cancellation: own, someone else's (403), admin override, already cancelled, unknown, already started.
- Browsing: booked/past slots hidden, specialty filter, "my appointments" isolation.
- Admin: slot overlap/past/unknown doctor, deleting booked slot, duplicate and in-use services, status filter.
- Security/pipeline: no token (401), token signed with a wrong key (401), role checks (403), patient booking vs a second patient (201 then 409), input validation (400).
Testing found two real bugs during development (an EF query that could not be translated, and record validation attributes
placed on properties instead of constructor parameters), both fixed.

## Known limitations / future work
Slot times are stored and seeded in UTC (no clinic time-zone conversion yet). Passwords and patient accounts live in the MVC
Identity store, not in the API database. No rate limiting or audit log.

## AI disclosure (backend)
Claude (Anthropic) helped write the backend code and tests (models, DbContext and migration, services, controllers, JWT setup,
xUnit tests, README and Postman collection). I decided the design and scope, ran the tests, and reviewed the result.
