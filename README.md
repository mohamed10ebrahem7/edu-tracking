# Edu Tracking

An ASP.NET Core MVC platform for running tutoring classes. Admins manage teacher, student,
parent and admin accounts; teachers publish their weekly working hours and time off, create
class groups with a weekly schedule, approve join requests and manage members on a week
schedule grid. Parent and student panels are in progress.

The solution follows **Clean Architecture** with an MVC presentation layer.
See [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md).

## Features

- Sign-in with ASP.NET Core Identity and four roles: Admin, Teacher, Parent, Student
- Admin panel: dashboard and user management (create, edit, activate/deactivate, reset password)
- Teacher panel: week schedule grid, class groups (create/edit, join requests, members,
  closing a single meeting), working hours and time off
- Times stored in UTC and shown in each user's time zone, safe across daylight-saving changes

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

### Adding a migration

```bash
dotnet ef migrations add <Name> -p src/EduTracking.Infrastructure -s src/EduTracking.Web -o Persistence/Migrations
```

## Project structure

```
EduTracking.sln
├── src/
│   ├── EduTracking.Domain/          # Entities, enums, Identity user/role, WallClock
│   ├── EduTracking.Application/     # Use-case services, page/form models, IApplicationDbContext
│   │   ├── Accounts/                #   account creation, activation, password reset
│   │   ├── Admin/                   #   teacher/student/parent/admin management
│   │   ├── Teaching/                #   class groups, schedule grid, availability
│   │   └── Common/                  #   DbContext port, shared UI helpers
│   ├── EduTracking.Infrastructure/  # EF Core DbContext, configurations, migrations, seeding, Identity
│   └── EduTracking.Web/             # MVC controllers, Razor views, static assets, composition root
└── tests/
    └── EduTracking.UnitTests/       # Architecture rules, time-zone logic, helpers
```

## Technologies

ASP.NET Core MVC 9, C#, Razor, ASP.NET Core Identity, Entity Framework Core (SQL Server),
Bootstrap, xUnit.

## License

This project is licensed under the MIT License.
