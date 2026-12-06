# Campus Events & Activities Platform (DEPI Capstone)

ASP.NET Core 8 MVC + EF Core (Code First) + SQL Server + ASP.NET Core Identity.

## Solution layout
| Project | Responsibility |
|---|---|
| `CampusEvents.Web` | MVC: controllers, views, view models, Identity setup |
| `CampusEvents.Core` | Entities, enums, DTOs, **services with all business rules** |
| `CampusEvents.Data` | `AppDbContext`, Fluent API, migrations, seed data |
| `CampusEvents.Tests` | xUnit tests (in-memory SQLite, real constraints) |

Controllers call services; services use `IApplicationDbContext`. No business logic in controllers.

## Decisions for the SRS open items
| ID | Decision |
|---|---|
| OD-01 | ASP.NET Core Identity. Public registration = Student; admin promotes to Organizer |
| OD-02 | Organizer creates **Draft** -> *Publish* sets **Pending** -> Admin **Approve** = Published (or Reject = back to Draft) |
| OD-03 | Attendance out of MVP (`EventRegistration.AttendedAt` reserved, nullable) |
| OD-04 | Dashboard: users, events (published/pending/cancelled), upcoming events, active registrations |
| OD-05 | Admin user management: list, activate/deactivate, change role |
| OD-06 | Cancelled event keeps its registrations; no notifications |

## Run it
```bash
# 1) create the first migration (once, then commit it)
dotnet ef migrations add InitialCreate -p CampusEvents.Data -s CampusEvents.Web -o Migrations

# 2) run (Development applies migrations + seeds demo data automatically)
dotnet run --project CampusEvents.Web

# 3) tests
dotnet test
```
Install the tool once if needed: `dotnet tool install --global dotnet-ef`.
Connection string: `CampusEvents.Web/appsettings.json` (LocalDB by default).

## Demo accounts (password `Pass@123`)
`admin@campus.test`, `organizer1@campus.test`, `organizer2@campus.test`, `student1@campus.test` ... `student3@campus.test`

Seed data covers every state: upcoming, full, ended, cancelled, pending, draft.

## Business rules -> where enforced
| Rule | Enforced in |
|---|---|
| BR-01 required fields | `EventInput` annotations + `EventService.ValidateAsync` |
| BR-02 no duplicate registration | `RegistrationService` + unique index `(EventId, StudentId)` |
| BR-03/07 capacity | `RegistrationService` inside a Serializable transaction |
| BR-04/05 cancelled / ended | `RegistrationService.RegisterAsync` |
| BR-06 owner or admin only | `EventService` (`CanModify`) + `[Authorize(Roles)]` |
| BR-08 server-side validation | all services |

## ERD
```mermaid
erDiagram
    ApplicationUser ||--o{ Event : organizes
    ApplicationUser ||--o{ EventRegistration : registers
    Category ||--o{ Event : classifies
    Event ||--o{ EventRegistration : has
```
(Full ERD with columns is in the project chat; export it to the diagrams folder for delivery.)

## Still to do for delivery
Use Case, 2 Sequence diagrams (Register, Create/Approve), Architecture and Class diagrams, test evidence screenshots, 5-8 min demo.
