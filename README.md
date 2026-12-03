# Edu Tracking

An ASP.NET Core MVC platform for running tutoring classes. Admins manage teacher, student,
parent and admin accounts; teachers publish their weekly working hours and time off, create
class groups with a weekly schedule, approve join requests and manage members on a week
schedule grid; students find classes, ask to join, and follow their schedule and results;
parents follow each linked child and can ask to join classes for them.

The solution follows **Clean Architecture** with an MVC presentation layer.
See [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md).

## Features

- Sign-in with ASP.NET Core Identity and four roles: Admin, Teacher, Parent, Student
- Admin panel: a dashboard built from live data (users, meetings, activity, what needs attention),
  user management (create, edit, activate/deactivate, reset password), subjects with English and
  Arabic names (add, edit, deactivate, delete when unused), and read-only views of
  every class, session and exam, institution reports over a date range, an activity log and roles
- Teacher panel: week schedule grid, class groups (create/edit, join requests, members),
  working hours and time off; a page per meeting (online link, cancelling, attendance with
  ratings and comments, session report); My Classes with meetings that still need attendance
  or a report; exams with a marking sheet and a "release results" step; a Students page
- Student portal: dashboard, find a class and ask to join, my classes and requests (withdraw,
  leave), weekly schedule and past sessions with feedback, reports and marks, my account
- Parent portal: family dashboard (coming up, requests, results, recent absences) and, per
  linked child, schedule and past sessions, classes and join requests, reports and marks;
  feedback a teacher keeps from parents stays hidden
- Sign-up for students and parents: parents add accounts for their children or link an existing
  child with a one-time code from the child; optional admin approval and an on/off switch
  (`Registration` in appsettings.json); sign-ups are rate-limited per IP
- Private sessions: students and parents see each teacher's free slots (from their working
  hours) with the hourly rate, which is per student; a student books for themselves and can
  invite friends by username (they join once they accept); a parent books one session for one
  or more children (price × children). Teachers see these marked "Private", can "Approve all",
  and set on the Availability page whether they take bookings, auto-approve and how much notice
  they need (the rate stays with the school)
- First sign-in with an admin-issued temporary password forces a password change (all roles)
- Times stored in UTC and shown in each user's time zone, safe across daylight-saving changes
- Arabic by default (right to left) with English as the second language: every page, message,
  validation error and date is translated; a switch in the top bar of every page changes the
  language (`Localization:DefaultCulture` in appsettings.json sets the default)

## Prerequisites

- .NET SDK 9.0+
- SQL Server (or LocalDB)

## Getting started

```bash
git clone https://github.com/<your-username>/edu-tracking.git
cd edu-tracking
dotnet restore
dotnet tool restore
```

Set `ConnectionStrings:DefaultConnection` in `src/EduTracking.Web/appsettings.json`
(or with user secrets), then create the database:

```bash
dotnet ef database update -p src/EduTracking.Infrastructure -s src/EduTracking.Web
```

To create a first admin on startup, configure the `SeedAdmin` section
(`UserName`, `Password`, optional `Email` and `FullName`), preferably with user secrets:

```bash
dotnet user-secrets --project src/EduTracking.Web set "SeedAdmin:UserName" "admin"
dotnet user-secrets --project src/EduTracking.Web set "SeedAdmin:Password" "<a strong password>"
```

Run and test:

```bash
dotnet run --project src/EduTracking.Web
dotnet test
```

The tests need no database server: the integration tests run the real services, Identity
sign-in, controllers and Razor views against an in-memory SQLite database. Set
`EDUTRACK_SNAPSHOT_DIR` to a folder to also save the student pages they visit as HTML.

### Translations

Arabic texts live in `src/EduTracking.Application/Localization/SharedResource.ar.resx`, keyed by
the English text. `python3 tools/i18n.py missing` lists texts marked in code that have no
Arabic yet; `python3 tools/i18n.py add FILE.tsv` adds `english<TAB>arabic` lines.
`TranslationCoverageTests` fails when a marked text has no translation. See
[docs/ARCHITECTURE.md](docs/ARCHITECTURE.md#localization).

### Adding a migration

```bash
dotnet ef migrations add <Name> -p src/EduTracking.Infrastructure -s src/EduTracking.Web -o Persistence/Migrations
```

## Project structure

```
EduTracking.slnx
├── src/
│   ├── EduTracking.Domain/          # Entities, enums, Identity user/role, WallClock
│   ├── EduTracking.Application/     # Use cases as MediatR commands/queries, page/form models, IApplicationDbContext
│   │   ├── Accounts/                #   account creation, activation, password reset
│   │   ├── Admin/                   #   teacher/student/parent/admin management
│   │   ├── Teaching/                #   classes, schedule grid, availability, meetings, exams
│   │   ├── Students/                #   student portal: classes, schedule, reports, dashboard
│   │   ├── Booking/                 #   private sessions: slots, prices, invitations
│   │   ├── Parents/                 #   parent portal and link codes, built on the student use cases
│   │   ├── Localization/            #   T()/N() texts and the Arabic translations
│   │   └── Common/                  #   DbContext port, CQRS interfaces, logging behavior, UI helpers
│   ├── EduTracking.Infrastructure/  # EF Core DbContext, configurations, migrations, seeding, Identity
│   └── EduTracking.Web/             # MVC controllers, Razor views, static assets, composition root
└── tests/
    ├── EduTracking.UnitTests/         # Architecture rules, time-zone logic, helpers
    └── EduTracking.IntegrationTests/  # Real handlers and the whole web app over in-memory SQLite
```

## Technologies

ASP.NET Core MVC 9, C#, Razor, ASP.NET Core Identity, Entity Framework Core (SQL Server),
MediatR 12.5.0 (CQRS), Bootstrap, xUnit.

## License

This project is licensed under the MIT License.
