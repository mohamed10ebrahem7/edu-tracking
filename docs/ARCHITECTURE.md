# Architecture

Edu Tracking combines three ideas:

| Idea | What it gives us | Where it lives |
| --- | --- | --- |
| **Clean Architecture** | Business rules do not depend on frameworks, the UI or the database. Dependencies point inward only. | Four projects: Domain ← Application ← Infrastructure / Web |
| **Domain-Driven Design** | The model speaks the language of education (student, course, enrollment, grade) and protects its own rules. | `EduTracking.Domain` |
| **MVC** | A thin presentation layer: controllers translate HTTP into use-case calls; views render view models. | `EduTracking.Web` |

## Layers and dependency rule

```
          ┌──────────────────────────┐
          │   Web (MVC, composition) │──────────┐
          └────────────┬─────────────┘          │
                       │ uses                   │ registers
          ┌────────────▼─────────────┐   ┌──────▼──────────────────┐
          │       Application        │◄──│     Infrastructure      │
          │ use cases, DTOs, Result  │   │ EF Core, repositories,  │
          └────────────┬─────────────┘   │ unit of work, events    │
                       │                 └──────┬──────────────────┘
          ┌────────────▼─────────────┐          │ implements interfaces
          │          Domain          │◄─────────┘
          │ aggregates, value objects│
          └──────────────────────────┘
```

- **Domain** references nothing (no EF Core, no ASP.NET).
- **Application** references only Domain (plus DI/logging abstractions).
- **Infrastructure** implements the interfaces declared inward (`IStudentRepository`, `ICourseRepository`,
  `IUnitOfWork`, `IDomainEventDispatcher`).
- **Web** is the composition root: `Program.cs` calls `AddApplication()` and `AddInfrastructure()`.
  Controllers depend only on Application interfaces (`IStudentService`, `ICourseService`, `IDashboardService`).

## Domain model (DDD)

### Aggregates

- **Student** (root) — `PersonName`, `Email`, active flag. Raises `StudentRegistered`.
- **Course** (root) — `CourseCode`, title, description, capacity, archived flag, and its **Enrollment** entities.

`Enrollment` lives *inside* the Course aggregate: it can only be created or changed through
`Course` (`Enroll`, `RecordProgress`, `CompleteEnrollment`, `Withdraw`). That lets the course enforce
its invariants in one place:

- a course cannot exceed its capacity, and capacity cannot drop below current enrollments;
- a student can have at most one *active* enrollment per course (re-enrolling after withdrawal is allowed);
- archived courses and inactive students cannot enroll; a course with active enrollments cannot be archived;
- progress is 0–100 % and never goes backwards; completed/withdrawn enrollments are closed.

Aggregates reference each other **by identity only** (`Enrollment.StudentId`), never by object reference.

### Value objects

`StudentId`, `CourseId`, `EnrollmentId` (strongly typed ids), `PersonName`, `Email` (validated, lower-cased),
`CourseCode` (validated, upper-cased), `Grade` (score 0–100 → letter A–F). They are immutable and validate
themselves on creation, so an invalid one cannot exist.

### Domain events

Aggregates record events (`StudentRegistered`, `StudentEnrolled`, `StudentWithdrawn`, `EnrollmentCompleted`).
`EduTrackingDbContext.SaveChangesAsync` collects them, saves, and then dispatches them to every
`IDomainEventHandler<T>`. `ActivityLogHandlers` writes an audit log; add handlers (e.g. notifications) without
touching the domain.

## Application layer

Each use case is a method on a service (`StudentService`, `CourseService`, `DashboardService`) that:

1. loads aggregates through repositories,
2. calls domain behaviour,
3. commits with `IUnitOfWork`,
4. returns a `Result` / `Result<T>`.

Expected failures are returned, not thrown: `ErrorKind.Validation` (a broken business rule — any
`DomainException` is translated automatically), `NotFound`, and `Conflict` (duplicate email or course code).
Reads return DTOs, so entities never leak to the UI.

## Infrastructure layer

- `EduTrackingDbContext` maps value objects with value converters and complex properties, uses the
  `_enrollments` backing field, and auto-includes enrollments so a Course is always loaded as a whole aggregate.
- Providers: SQL Server (default, migrations in `Persistence/Migrations`) or SQLite (`Database:Provider=Sqlite`,
  schema created directly — handy for local development and tests).

## Presentation (MVC)

- **Controllers** (`HomeController`, `StudentsController`, `CoursesController`) are thin: validate input,
  call one application service method, and map the `Result` to a view, a redirect with a flash message, or a 404.
- **View models** (`Models/…`) carry form input with data annotations for immediate feedback; the domain
  still enforces every rule.
- **Views** use Razor + Bootstrap; `_StatusMessage` shows success/error flash messages.

## Adding a feature (checklist)

1. Model the behaviour in Domain (method on an aggregate, new value object or event) and unit-test it.
2. Add a use-case method + DTO/command in Application.
3. If persistence changes: update the EF configuration and add a migration.
4. Add the controller action, view model and view in Web.
