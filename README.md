# Edu Tracking

An ASP.NET Core MVC application for managing and tracking educational activities:
register students, create courses, enroll students, record their progress and final grades,
and see an overview on the dashboard.

The code is organised with **Clean Architecture** and **Domain-Driven Design**, with
**MVC** as the presentation layer. See [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md) for details.

## Features

- Students: register, edit, deactivate/reactivate, view enrollments and average score
- Courses: create, edit, archive, capacity limits
- Enrollments: enroll, record progress, complete with a grade (A–F), withdraw
- Dashboard with active students, open courses, enrollments and average score
- ASP.NET Core MVC with Razor views, Entity Framework Core, SQL Server (SQLite for local dev)

## Prerequisites

- .NET SDK 9.0+
- SQL Server or LocalDB (optional: SQLite works without any database server)

## Getting started

```bash
git clone https://github.com/<your-username>/edu-tracking.git
cd edu-tracking
dotnet restore
dotnet build
dotnet test
```

### Run with SQL Server / LocalDB (default)

Set `ConnectionStrings:EduTracking` in `src/EduTracking.Web/appsettings.json` if you are not using LocalDB, then:

```bash
dotnet run --project src/EduTracking.Web
```

In Development, pending EF Core migrations are applied on startup
(control this with `Database:InitializeOnStartup`).

### Run with SQLite (no database server needed)

```bash
Database__Provider=Sqlite ConnectionStrings__EduTracking="Data Source=edu.db" \
  dotnet run --project src/EduTracking.Web
```

### Database migrations (SQL Server)

```bash
dotnet tool restore
dotnet ef migrations add <Name> -p src/EduTracking.Infrastructure -o Persistence/Migrations
```

## Project structure

```
EduTracking.sln
├── src/
│   ├── EduTracking.Domain/          # Entities, value objects, aggregates, domain events, repository interfaces
│   ├── EduTracking.Application/     # Use cases (services), commands, DTOs, Result type, event handlers
│   ├── EduTracking.Infrastructure/  # EF Core DbContext, mappings, repositories, migrations, event dispatch
│   └── EduTracking.Web/             # MVC: controllers, view models, Razor views, composition root
└── tests/
    ├── EduTracking.Domain.Tests/        # Unit tests for business rules
    └── EduTracking.IntegrationTests/    # Application + EF Core against in-memory SQLite
```

## Technologies

- ASP.NET Core MVC, C#, Razor
- Entity Framework Core (SQL Server, SQLite)
- Bootstrap, jQuery validation
- xUnit

## License

This project is licensed under the MIT License.
