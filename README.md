# MedicalAppointmentSystem
An outpatient appointment scheduling system where patients browse time slots by specialty to book, view, or cancel consultations. Clinic coordinators manage clinical services, configure practitioner availability, and oversee or cancel facility-wide bookings. Includes seed doctors, 30-minute slots, and sample accounts.


## Backend (WebAPI) — `MedicalAppointmentSystem.Api`

ASP.NET Core WebAPI + EF Core (SQL Server). Business rules live in `Services/BookingService.cs`
(conflict detection); the DB adds a filtered unique index on `Appointments (DoctorId, Start) WHERE Status = Booked`.

### Run locally
```bash
cd MedicalAppointmentSystem.Api
dotnet user-secrets init
dotnet user-secrets set "Jwt:Key" "<at least 32 random characters>"
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Server=localhost,1433;Database=MedicalAppointmentDb;User Id=sa;Password=<pwd>;TrustServerCertificate=True"
dotnet run   # Development: applies migrations + seeds doctors/slots, exposes POST /api/dev/token
```
Tests: `dotnet test` (SQLite in memory; no SQL Server needed).

### JWT contract (MVC must mint tokens like this)
HS256, claims `sub` = Identity user id, `role` = `Patient` | `Admin`; issuer `MedicalAppointmentSystem.Mvc`,
audience `MedicalAppointmentSystem.Api`, same `Jwt:Key` on both apps. Header: `Authorization: Bearer <token>`.
`Services/JwtTokenService.cs` shows the exact token creation.

### Endpoints
| Method | Route | Who | Notes |
|---|---|---|---|
| GET | `/api/specialties` | any user | |
| GET | `/api/slots?specialtyId=&date=yyyy-MM-dd` | any user | future, free slots only |
| POST | `/api/appointments` `{ "slotId": 1 }` | Patient | 201 / 404 / 409 (conflict) / 400 (past) |
| GET | `/api/appointments/mine` | any user | |
| DELETE | `/api/appointments/{id}` | owner or Admin | 204 / 403 / 404 / 409 |
| GET | `/api/admin/appointments?doctorId=&date=&status=` | Admin | |
| POST/PUT/DELETE | `/api/admin/specialties[/{id}]` | Admin | |
| GET/POST | `/api/admin/doctors` | Admin | |
| POST/DELETE | `/api/admin/slots[/{id}]` | Admin | overlap with same doctor → 409 |
| POST | `/api/dev/token` `{userId, role}` | Development only | for Postman |

### For Azure (DevOps)
Config keys: `ConnectionStrings:DefaultConnection`, `Jwt:Key` (Key Vault), `Database:MigrateOnStartup=true`
(once, to create the schema), `Database:Seed=true` (once, for demo data). Slot times are stored in UTC.

### Run everything with Docker (SQL Server + API)
```bash
cp .env.example .env        # then edit SA_PASSWORD and JWT_KEY
docker compose up --build   # API on http://localhost:5087, migrations + demo data applied automatically
```
Then import `docs/MedicalAppointmentSystem.postman_collection.json` into Postman and run the collection.
Compose runs the API in Development mode (dev token endpoint on). In Azure use Key Vault and Production mode instead.

## Frontend (MVC) — `MedicalAppointmentSystem`

ASP.NET Core MVC + ASP.NET Identity (EF Core, SQL Server). It owns the screens and the login; every business rule
stays in the WebAPI. After login the MVC app mints the JWT described above (server-side only, never sent to the
browser) and a typed `HttpClient` (`Services/MedicalApiClient.cs`) attaches it to every API call
(`Services/ApiBearerTokenHandler.cs`).

### Run locally (API + MVC together)
```bash
cd MedicalAppointmentSystem
dotnet user-secrets set "Jwt:Key" "<the SAME key as the API>"
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "<same connection string as the API is fine>"
dotnet run   # Development: applies the Identity migration, creates roles + demo accounts
```
Start the API first (`http://localhost:5087`, set in `Api:BaseUrl`). In Visual Studio, pick the **MVC + API**
launch profile (or *Configure Startup Projects → Multiple*: Api + MedicalAppointmentSystem).
Identity tables can share the API database: they use their own `__IdentityMigrationsHistory` table.

*Troubleshooting (Visual Studio, multiple startup projects):* VS may start a project without its launch profile, so it
runs as Production (no user-secrets): the MVC app stops on "Jwt:Key is missing", or the API never listens on 5087. Fix:
make each project the single startup project once and pick its profile (`http` for the API, `https` for the MVC app)
from the toolbar, then switch back to multiple startup projects.

Demo accounts (Development only, `appsettings.Development.json`):

| Role | E-mail | Password |
|---|---|---|
| Admin (clinic coordinator) | `admin@clinic.test` | `Admin123!` |
| Patient | `patient1@clinic.test` | `Patient123!` |
| Patient | `patient2@clinic.test` | `Patient123!` |

New users can self-register; they always get the `Patient` role (admins are never self-registered).

**Sign in with Google (optional, from the DevOps setup):** shown only when both keys are set:
```bash
dotnet user-secrets set "Authentication:Google:ClientId" "<client id>"
dotnet user-secrets set "Authentication:Google:ClientSecret" "<client secret>"
```
Google users get a normal Identity account with the `Patient` role (linked by e-mail), so their API calls carry the
same JWT as everyone else. Google Cloud redirect URI: `https://<mvc host>/signin-google`.

### Screens
| Who | Screen | Route | API calls |
|---|---|---|---|
| anyone | Sign in / Register / Sign out | `/Account/...` | — (Identity) |
| Patient | Book a visit: free slots by specialty + date, book | `/Slots` | `GET specialties`, `GET slots`, `POST appointments` |
| Patient | My appointments: upcoming (cancel) + history | `/Appointments` | `GET appointments/mine`, `DELETE appointments/{id}` |
| Admin | All bookings: filter by practitioner/date/status, cancel any | `/Admin/Appointments` | `GET admin/appointments`, `DELETE appointments/{id}` |
| Admin | Services: add, rename, delete | `/Admin/Specialties` | `POST/PUT/DELETE admin/specialties` |
| Admin | Practitioners: list, add | `/Admin/Doctors` | `GET/POST admin/doctors` |
| Admin | Availability: add slot, remove free slot | `/Admin/Slots` | `POST/DELETE admin/slots`, `GET slots` |

API errors (400/403/404/409 ProblemDetails) are shown to the user as a banner with the API's message, e.g.
*"You already have an appointment that overlaps this time."* All times are shown and entered in UTC.

### Docker and Azure (DevOps)
`MedicalAppointmentSystem/Dockerfile` builds the MVC image (`docker build -t mas-mvc MedicalAppointmentSystem`).
`.dockerignore` keeps every `appsettings*.json` out of the image, so pass all settings as environment variables
(`Api__BaseUrl`, `Jwt__Key`, `ConnectionStrings__DefaultConnection`, ...). The Azure Web Deploy profile is in
`Properties/PublishProfiles/`.

Config keys: `ConnectionStrings:DefaultConnection`, `Jwt:Key` (same Key Vault secret as the API), `Api:BaseUrl`
(the `g2-api` URL), `Authentication:Google:ClientId/ClientSecret` (optional), `Database:MigrateOnStartup=true` (once,
to create the Identity tables). Demo accounts are only
seeded when `Database:Seed=true` **and** a `SeedUsers` list is configured.
