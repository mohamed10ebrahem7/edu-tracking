# Architecture

Edu Tracking is split into four projects. Dependencies point **inward only**:

```
          ┌────────────────────────────┐
          │  Web (MVC, composition)    │────────────┐
          └─────────────┬──────────────┘            │ registers
                        │ calls use cases           │
          ┌─────────────▼──────────────┐   ┌────────▼─────────────────┐
          │        Application         │◄──│      Infrastructure      │
          │ commands, queries, models  │   │ EF Core, Identity stores,│
          │ IApplicationDbContext      │   │ migrations, seeding      │
          └─────────────┬──────────────┘   └────────┬─────────────────┘
          ┌─────────────▼──────────────┐            │
          │           Domain           │◄───────────┘
          │ entities, enums, WallClock │
          └────────────────────────────┘
```

`tests/EduTracking.UnitTests/ArchitectureTests.cs` fails the build's tests if a layer
starts referencing an outer one. `tests/EduTracking.IntegrationTests` runs the real
Application handlers and the whole web app (via `WebApplicationFactory`) over in-memory
SQLite, with a test-only context that adapts rowversion and decimal columns to SQLite.

## Domain — `EduTracking.Domain`

The business model, with no ASP.NET Core or EF Core reference.

- **People:** `ApplicationUser` (login, name, time zone, active flag) with one profile:
  `Teacher`, `Student` or `Parent`. Profiles share the user's id. `ParentStudent` links parents
  and children. Roles are listed in `AppRoles`.
- **Catalogue:** `Subject`, `TeacherSubject`.
- **Teacher availability:** `TeacherWeeklyAvailability` (working hours), `TeacherTimeOff`,
  `TeacherSlot` (a dated block on the schedule).
- **Classes:** `ClassGroup` (subject, grade, kind, capacity, date range) with its
  `ClassGroupSchedule` (weekday rows) and `ClassGroupMember`s; each dated meeting is a
  `Session` with `SessionParticipant`s and an optional `SessionReport`.
  `BookingRequest` is a student's request to join a group.
- **Exams:** `Exam`, `ExamAttempt`.
- **`WallClock`:** converts between a user's local wall-clock time and UTC, date by date,
  so schedules stay correct across daylight-saving changes.

**Compromise:** `ApplicationUser`/`ApplicationRole` extend the Identity base classes, so the
Domain references `Microsoft.Extensions.Identity.Stores`. That package contains only plain
classes (no ASP.NET Core, no EF Core). Removing it would mean a separate user table and
mapping, which isn't worth it for this app.

## Application — `EduTracking.Application`

Every use case is a **MediatR command or query** (CQRS), grouped by feature:

| Folder | Use cases |
| --- | --- |
| `Accounts/` | Change password, reset a password, activate/deactivate; `Registration/`: student and parent sign-up |
| `Admin/` | One subfolder per admin page: `Teachers`, `Students`, `Parents`, `Admins`, `Approvals`, `Subjects` (edit) and `Dashboard`, `Activity`, `Classes`, `Sessions`, `Exams`, `Reports`, `Settings` (read-only oversight) |
| `Teaching/` | `Classes` (classes and join requests), `Schedule` (week grid), `Availability`, `Meetings` (meeting page, link, cancel, attendance, report), `MyClasses`, `Exams` (exams, marking, releasing results), `Students`; plus `ClassPlaces` (the one way a place is claimed or released), `PrivateSessions` and `TeacherContext` (teacher's clock and subject line) |
| `Students/` | `Portal`, `Classes`, `Schedule`, `Reports`, `Dashboard` |
| `Booking/` | Teachers taking bookings, their free slots and prices, booking a private session (student with invited friends, or parent for children), answering invitations |
| `Parents/` | `Linking` (one-time link codes) and `Portal` (the parent's linked children and every parent page, built on the student use cases) |

### Commands, queries and handlers

- One file per use case holds the request and its handler, e.g. `Admin/Subjects/CreateSubject.cs`:

  ```csharp
  public sealed record CreateSubjectCommand(SubjectFormViewModel Form) : ICommand<SubjectResult>;

  internal sealed class CreateSubjectCommandHandler(IApplicationDbContext db, AdminSubjectSupport shared)
      : ICommandHandler<CreateSubjectCommand, SubjectResult> { ... }
  ```

- **Queries** (`IQuery<T>`, named `...Query`) only read: they build a page or a list. **Commands**
  (`ICommand<T>` or `ICommand`, named `...Command`) change state and return a result with the
  message to show. The interfaces are in `Common/Messaging`.
- Controllers take only `ISender` (plus Identity managers and options) and call
  `sender.Send(new XxxQuery(...))`. A use case that needs another one sends it too.
- Code several handlers of a feature share (validation, loading a teacher, building a row) lives
  in that folder's `...Support` class (e.g. `ClassGroupSupport`, `BookingSupport`), registered
  scoped. Support classes are not use cases and controllers never see them.
- `LoggingBehavior` wraps every request: it logs the request name and duration, warns above
  500 ms and logs failures. It never logs request contents (they can hold passwords).
- `ArchitectureTests` check that requests are public sealed records named after their kind,
  each has exactly one internal sealed `...Handler`, query handlers never call `SaveChanges`,
  and controllers take no Application type other than through `ISender`.
- MediatR is pinned to **12.5.0**, the last Apache-2.0 release (13 and later need a commercial
  licence for some uses). Upgrade only after checking its licence.

Each feature folder has a `Models/` folder (or a `...Models.cs` file) with the page and form
models the use cases build and accept. Handlers query through **`IApplicationDbContext`** (in
`Common/`): a port that lists the `DbSet`s, `Database` (for transactions) and `SaveChangesAsync`.
The Application layer references EF Core's base package for LINQ (`ToListAsync`,
`ExecuteUpdateAsync`), but never a database provider or the concrete context.
`AddApplication()` registers MediatR, the handlers, the behavior and the support classes.

### How the student portal connects to the other panels

- A student's join request is a `BookingRequest`; it shows on the teacher's class page, and
  approval, decline and removal stay in `Teaching/Classes` (`ClassGroupSupport`). Auto-approval
  calls the same `ApproveRequestAsync`, and leaving a class releases the place through `ClassPlaces`, so a
  place is only ever claimed or freed one way.
- A meeting belongs to a student when it falls inside a period they were a member of the
  class, or when attendance was recorded for them. Times are converted with `WallClock` into
  the student's own time zone.
- Student use cases take the acting user separately from the student, so a parent portal can
  reuse them for each child.

### Self-service sign-up

- `RegisterStudentCommand` and `RegisterParentCommand` create student and parent accounts (and a
  parent's child accounts) through the same `AccountManager` path as admins, then marks them `IsSelfRegistered`
  with no forced password change. With `Registration:RequireApproval` they start inactive and
  `AwaitingApproval`; admins approve or decline them on Users > Approvals.
- A parent can only be linked to a child they created, or one whose one-time code they hold
  (`Parents/Linking`): the student creates the code, it expires after 48 hours, works once,
  and every failure returns the same message. Admin linking is unchanged.
- Sign-up and link posts share a per-IP rate limit (`Registration:PermitLimit` per
  `WindowMinutes`).

### Admin panel

- Everything on the dashboard is queried on each request; nothing is hard-coded.
- The activity feed and log are built from timestamps the system already stores (accounts,
  join requests and answers, classes, cancellations, attendance, exams, released results).
  There is no audit table, so it is called an activity log, not an audit trail.
- Classes, sessions and exams are read-only for admins: teachers own them. "Needs attention"
  and attendance figures use the same rules as the teacher and student screens.
- Subjects (`Admin/Subjects`) are the one catalogue admins edit: an English and an Arabic
  name and a unique code. A deactivated subject stays on existing classes, exams and teacher
  assignments but is no longer offered for new classes, exams, private sessions or teacher
  assignments; a class or exam already on it can still be edited. Only a subject nothing uses
  can be deleted.

### Parent portal

- A parent sees only the active children an admin linked to them (`ParentStudent`).
  `ParentHeader.Resolve` picks the child a page is about; `ParentController.ForChildAsync`
  turns an unlinked child into a 404, also for posts.
- Parent pages reuse the student queries. `GetStudentHistoryQuery` and `GetStudentReportQuery`
  take `ForParent`: the teacher's rating and comment are left
  out (and out of averages) where the teacher unticked "Parents can see"
  (`SessionParticipant.IsVisibleToParent`). Attendance and released results are always shown.
- Join requests, withdrawals and leaving go through the `Students/Classes` commands with the parent as
  the acting user; the teacher's request list shows "by <name> (parent)".

### Private sessions

- A private session is a one-meeting `ClassGroup` with `IsPrivate` (migration
  `PrivateSessions`), created by sending the teacher's own `CreateClassCommand`, so working hours, overlaps
  and time off are checked exactly as for a teacher's own class. The unique index on
  `TeacherSlot (TeacherId, StartUtc)` stops two people booking the same time.
- Free slots are the `Free` cells of `GetTeacherWeekQuery`, from now plus the
  teacher's notice up to four weeks ahead. Students, parents and the teacher's own grid all
  read the same cells. Slot keys travel in URLs as UTC strings (`SlotKey.Parse`).
- Price: `Teacher.HourlyRate` (or the subject override) × hours is the price **per student**;
  a booking costs that times the students in it.
- Who is in it: each student gets a `BookingRequest`. The booker's students start `Pending`;
  friends invited by username start `Invited` (stored as an int, no migration) and only turn
  `Pending` when they accept. A parent can only book for children linked to them, and the
  children need not accept. Approval (one by one, "Approve all", or the teacher's
  auto-approve) goes through `ApproveRequestAsync`, so places are claimed through `ClassPlaces`.
- `PrivateSessions.ReleaseIfEmptyAsync` frees the slot again when nobody is in the session or
  waiting (pending or invited) before it starts, after any decline, removal, withdrawal or
  leaving. Private sessions never appear in the class catalog.
- Teachers set `IsAcceptingBookings`, `AutoApproveBookings` and `MinBookingNoticeHours` on
  the Availability page; the hourly rate is set by admins.

### How the teacher side feeds the student portal

- The students of a meeting (for attendance) are found with the same membership rule the
  student schedule uses, so a teacher marks exactly the students who see that meeting.
- Saving attendance creates one `SessionParticipant` per student and marks the meeting
  Completed when everyone is marked. A cancelled meeting stays on record as
  `CancelledByTeacher` and keeps its slot blocked.
- An exam belongs to a subject and grade, not a class: its expected students are the teacher's
  current students in classes of that subject and grade, matching the student's "upcoming exams".
  Marks are visible to students only after `Exam.ResultsReleasedAtUtc` is set
  (migration `ExamResultsReleased`); marks lock the exam's marking scheme.
- Admin-issued temporary passwords (`MustChangePassword`) become a cookie claim
  (`AppClaimsPrincipalFactory`); `RequirePasswordChangeFilter` keeps such users on the
  change-password page until they choose their own.

## Infrastructure — `EduTracking.Infrastructure`

- `Persistence/ApplicationDbContext`: the `IdentityDbContext` that implements
  `IApplicationDbContext` and stamps `IAuditable` timestamps.
- `Persistence/Configurations`: Fluent API mappings; `Persistence/Migrations`: SQL Server migrations.
- `Persistence/DbInitializer`: seeds roles, the first admin (from `SeedAdmin` config) and subjects.
- `AddInfrastructure()` registers SQL Server, the context and ASP.NET Core Identity.

## Web — `EduTracking.Web` (MVC)

- **Controllers:** `Account` (sign in/out, change password), `Admin`, `Teacher`, `Parent`, `Student`, `Home`.
  They are protected by role, read the current user id from claims, send one command or query
  through `ISender`, and render a view or redirect with a message.
- **Views:** Razor with a shared panel layout (`_PanelLayout`, sidebars, topbar, stat cards) and `panel.css`.
- `Infrastructure/RolePanel` sends a signed-in user to their role's panel.
- `Program.cs` is the composition root: `AddApplication()`, `AddInfrastructure()`, cookie settings, pipeline.

## Localization

Arabic is the default language and English the second. Arabic pages render right to left with
the RTL Bootstrap build.

- **Choosing the language:** `Web/Infrastructure/AppCultures` sets up `ar-EG` (Gregorian
  calendar, Western digits) and `en-US`. `Localization:DefaultCulture` picks the default;
  `LanguageController.Set` stores a visitor's choice in the culture cookie. The browser's
  language is ignored, so everyone starts in Arabic.
- **Writing text:** the English text is the key. In views and services, `T("Text")` or
  `T("{0} free", n)` translates for the current request. `N("Text")` only marks a text that is
  stored or kept in a constant (stat card labels, statuses, time-zone names); it is translated
  with `T(...)` where it is shown. `Localization/StoredTexts` lists stored English values
  such as enum names. Identity errors are translated by `LocalizedIdentityErrors`, and
  `[Display]`/validation messages by the data-annotation localizer.
- **Translations:** `Localization/SharedResource.ar.resx` is embedded as a plain file and read
  by `Text` into a case-sensitive dictionary (the resource compiler would drop keys that differ
  only in case, such as "Open" and "open").
- **Shared helpers in `Common/Ui`:** labels for grades, class kinds, days, roles, time zones,
  attendance and relationships; `Join` (Arabic comma); `Pattern("MMM d")` puts the day first in
  Arabic; `WeekRange` and `TimeRange` (kept left to right inside Arabic text).
- **Subject names in both languages:** `Subject.NameAr` holds the Arabic name. Queries pick
  `IsArabic ? s.NameAr ?? s.Name : s.Name`; EF sends `IsArabic` as a parameter, so the choice is
  made in SQL and a subject with no Arabic name falls back to English. Class and exam searches
  match either name. Admins edit both names on Management > Subjects. `DbInitializer` seeds the
  starter subjects with both names and fills `NameAr` on older databases.
- **Name search:** `ApplicationUser.SearchName` is `FullName` folded by `Domain/Common/SearchText`
  (hamza forms of alef → ا, ى → ي, ة → ه, diacritics and tatweel removed, lower case). The
  `FullName` setter keeps it in step, and searches compare it with the folded search term, so
  "احمد" finds "أحمد" and "فاطمه" finds "فاطمة" on SQL Server and SQLite alike. `DbInitializer`
  fills it for accounts created before the column existed.
- **Not translated:** what users type (names, class titles, comments) is shown as entered. Usernames, e-mails, codes and links are marked
  `ltr-text`, and their inputs `dir="ltr"`.
- **Tests:** `TranslationCoverageTests` checks every marked text has Arabic with the same
  placeholders. `StudentArabicTests`, `TeacherArabicTests`, `ParentArabicTests` and
  `AdminArabicTests` open every page of each panel in Arabic and fail on any English word left.
- **Tooling:** `tools/i18n.py missing` lists marked texts without Arabic; `tools/i18n.py add
  FILE.tsv` adds `english<TAB>arabic` lines to the resx.

## Adding a feature

1. Add or change entities in Domain; map them in `Infrastructure/Persistence/Configurations`.
2. Add a migration (see README).
3. Add the use case as a `...Query` or `...Command` record with its internal sealed handler (and
   any page/form model) in the matching Application folder; expose new `DbSet`s on
   `IApplicationDbContext` if needed. Handlers are found automatically.
4. Add the controller action (`sender.Send(...)`) and view in Web. Wrap visible text in `T(...)`, then run
   `tools/i18n.py missing` and add the Arabic.
