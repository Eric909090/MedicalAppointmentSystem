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
