using EduTracking.Application.Teaching;
using EduTracking.Domain;
using EduTracking.Domain.Identity;
using EduTracking.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace EduTracking.IntegrationTests;

/// <summary>Builds realistic data through the same services the panels use.</summary>
public static class Seed
{
    public const string Zone = "Africa/Cairo";
    public const string Password = "Passw0rdPassw0rd";

    public static Task<Guid> UserAsync(TestApp app, string name, string role, Action<ApplicationUser>? configure = null) =>
        app.Run(async sp =>
        {
            var users = sp.GetRequiredService<UserManager<ApplicationUser>>();
            var roles = sp.GetRequiredService<RoleManager<ApplicationRole>>();
            if (!await roles.RoleExistsAsync(role))
            {
                await roles.CreateAsync(new ApplicationRole(role));
            }

            var user = new ApplicationUser
            {
                UserName = name.ToLowerInvariant().Replace(' ', '.'),
                FullName = name,
                TimeZoneId = Zone,
                CreatedAtUtc = DateTime.UtcNow
            };
            configure?.Invoke(user);

            var created = await users.CreateAsync(user, Password);
            Assert.True(created.Succeeded, string.Join(" ", created.Errors.Select(e => e.Description)));
            await users.AddToRoleAsync(user, role);
            return user.Id;
        });

    public static async Task<Guid> StudentAsync(TestApp app, string name = "Sara Ali", GradeLevel grade = GradeLevel.Grade7,
        Action<ApplicationUser>? configure = null)
    {
        var id = await UserAsync(app, name, AppRoles.Student, configure);
        await app.Db(async db =>
        {
            db.Students.Add(new Student { UserId = id, GradeLevel = grade, School = "Cairo School" });
            return await db.SaveChangesAsync();
        });
        return id;
    }

    /// <summary>A parent linked to <paramref name="children"/>, as an admin would link them.</summary>
    public static Task<Guid> ParentAsync(TestApp app, string name, params Guid[] children) =>
        ParentAsync(app, name, null, children);

    /// <param name="userName">Needed when <paramref name="name"/> is not Latin (usernames are).</param>
    public static async Task<Guid> ParentAsync(TestApp app, string name, string? userName, params Guid[] children)
    {
        var id = await UserAsync(app, name, AppRoles.Parent, userName is null ? null : u => u.UserName = userName);
        await app.Db(db =>
        {
            db.Parents.Add(new Parent { UserId = id });
            foreach (var child in children)
            {
                db.ParentStudents.Add(new ParentStudent
                {
                    ParentId = id, StudentId = child, Relationship = "Mother", IsPrimaryContact = child == children[0]
                });
            }
            return db.SaveChangesAsync();
        });
        return id;
    }

    public static Task<int> SubjectAsync(TestApp app, string name = "Mathematics", string code = "MATH", string? nameAr = null) =>
        app.Db(async db =>
        {
            var subject = new Subject { Name = name, Code = code, NameAr = nameAr };
            db.Subjects.Add(subject);
            await db.SaveChangesAsync();
            return subject.Id;
        });

    /// <summary>A teacher of <paramref name="subjectId"/> who works 08:00-20:00 every day.</summary>
    public static async Task<Guid> TeacherAsync(TestApp app, int subjectId, string name = "Omar Hassan",
        Action<Teacher>? configure = null, string? userName = null)
    {
        var id = await UserAsync(app, name, AppRoles.Teacher, userName is null ? null : u => u.UserName = userName);
        await app.Db(async db =>
        {
            var teacher = new Teacher { UserId = id, HourlyRate = 100, MinBookingNoticeHours = 0 };
            configure?.Invoke(teacher);
            db.Teachers.Add(teacher);
            db.TeacherSubjects.Add(new TeacherSubject { TeacherId = id, SubjectId = subjectId });
            foreach (var day in Enum.GetValues<DayOfWeek>())
            {
                db.TeacherAvailabilities.Add(new TeacherWeeklyAvailability
                {
                    TeacherId = id, DayOfWeek = day, StartTime = new TimeOnly(8, 0), EndTime = new TimeOnly(20, 0)
                });
            }
            return await db.SaveChangesAsync();
        });
        return id;
    }

    /// <summary>
    /// A weekly class created through the teacher's own service, meeting on
    /// <paramref name="day"/> at <paramref name="hour"/>:00 for an hour (teacher's time) from <paramref name="start"/> for
    /// <paramref name="weeks"/> weeks.
    /// </summary>
    public static async Task<int> ClassAsync(TestApp app, Guid teacherId, int subjectId, DateOnly start,
        DayOfWeek day, GradeLevel grade = GradeLevel.Grade7, int maxStudents = 5, int weeks = 4,
        string? title = null, bool open = true, int hour = 16)
    {
        var form = new ClassGroupFormViewModel
        {
            SubjectId = subjectId,
            GradeLevel = grade,
            Kind = ClassKind.Lecture,
            Title = title,
            MaxStudents = maxStudents,
            StartDate = start,
            EndDate = start.AddDays(7 * weeks - 1),
            RepeatsWeekly = true,
            IsOpenForEnrollment = open,
            Days = ClassGroupFormViewModel.EmptyWeek()
        };
        var row = form.Days.Single(d => d.DayOfWeek == day);
        row.Selected = true;
        row.StartTime = new TimeOnly(hour, 0);
        row.EndTime = new TimeOnly(hour + 1, 0);

        var result = await app.Service<ClassGroupService, GroupResult>(s => s.CreateAsync(teacherId, form));
        Assert.True(result.Succeeded, result.Error);
        return result.GroupId;
    }

    /// <summary>Tomorrow in the seed time zone, so generated meetings are in the future.</summary>
    public static DateOnly Tomorrow() =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, TimeZoneInfo.FindSystemTimeZoneById(Zone))).AddDays(1);
}

/// <summary>Helpers for what teachers will record once their screens exist.</summary>
public static class Classroom
{
    /// <summary>Asks to join and has the teacher approve, through the real services.</summary>
    public static Task JoinAsync(TestApp app, Guid studentId, int groupId) =>
        app.Run(async sp =>
        {
            var students = sp.GetRequiredService<EduTracking.Application.Students.StudentClassService>();
            var groups = sp.GetRequiredService<ClassGroupService>();
            var asked = await students.RequestToJoinAsync(studentId, groupId, null, studentId);
            Assert.True(asked.Succeeded, asked.Error);
            var db = sp.GetRequiredService<ApplicationDbContext>();
            var request = db.BookingRequests.Single(r => r.ClassGroupId == groupId && r.StudentId == studentId
                && r.Status == BookingRequestStatus.Pending);
            var approved = await groups.ApproveRequestAsync(request.TeacherId, request.Id, request.TeacherId);
            Assert.True(approved.Succeeded, approved.Error);
        });

    /// <summary>
    /// Moves every meeting of a class back by <paramref name="weeks"/> weeks (and its member's
    /// join dates with it), so tests can have history without waiting for time to pass.
    /// </summary>
    public static Task<int> ShiftIntoPastAsync(TestApp app, int groupId, int weeks) =>
        app.Db(async db =>
        {
            var shift = TimeSpan.FromDays(7 * weeks);
            foreach (var session in db.Sessions.Include(s => s.Slot).Where(s => s.ClassGroupId == groupId).ToList())
            {
                session.StartUtc -= shift;
                session.EndUtc -= shift;
                session.Slot.StartUtc -= shift;
                session.Slot.EndUtc -= shift;
            }
            foreach (var member in db.ClassGroupMembers.Where(m => m.ClassGroupId == groupId).ToList())
            {
                member.JoinedAtUtc -= shift;
            }
            return await db.SaveChangesAsync();
        });

    public static Task<List<long>> SessionIdsAsync(TestApp app, int groupId) =>
        app.Db(db => db.Sessions.Where(s => s.ClassGroupId == groupId).OrderBy(s => s.StartUtc).Select(s => s.Id).ToListAsync());

    public static Task<int> MarkAsync(TestApp app, long sessionId, Guid studentId, AttendanceStatus attendance,
        byte? rating = null, string? comment = null) =>
        app.Db(async db =>
        {
            var session = await db.Sessions.SingleAsync(s => s.Id == sessionId);
            db.SessionParticipants.Add(new SessionParticipant
            {
                SessionId = sessionId,
                StudentId = studentId,
                BookedByUserId = studentId,
                BookedAtUtc = session.StartUtc.AddDays(-1),
                Attendance = attendance,
                PerformanceRating = rating,
                TeacherComment = comment,
                MarkedByUserId = session.TeacherId,
                MarkedAtUtc = session.EndUtc
            });
            session.SeatsTaken++;
            return await db.SaveChangesAsync();
        });

    public static Task<int> ReportAsync(TestApp app, long sessionId, string topics, string? homework) =>
        app.Db(async db =>
        {
            var session = await db.Sessions.SingleAsync(s => s.Id == sessionId);
            db.SessionReports.Add(new SessionReport
            {
                SessionId = sessionId, TopicsCovered = topics, Homework = homework, CreatedByUserId = session.TeacherId
            });
            return await db.SaveChangesAsync();
        });

    public static Task<int> ExamAsync(TestApp app, Guid teacherId, int subjectId, string title, DateTime? scheduledAtUtc,
        decimal total = 100, decimal pass = 50, bool published = true, GradeLevel grade = GradeLevel.Grade7) =>
        app.Db(async db =>
        {
            var exam = new Exam
            {
                Title = title, SubjectId = subjectId, CreatedByTeacherId = teacherId, GradeLevel = grade,
                TotalMarks = total, PassMarks = pass, ScheduledAtUtc = scheduledAtUtc, DurationMinutes = 45,
                IsPublished = published
            };
            db.Exams.Add(exam);
            await db.SaveChangesAsync();
            return exam.Id;
        });

    /// <summary>Records a mark and, unless told otherwise, releases the exam's results.</summary>
    public static Task<int> MarkExamAsync(TestApp app, int examId, Guid studentId, decimal? score, string? grade = null,
        string? feedback = null, bool release = true) =>
        app.Db(async db =>
        {
            db.ExamAttempts.Add(new ExamAttempt
            {
                ExamId = examId, StudentId = studentId, Score = score, Grade = grade, TeacherFeedback = feedback,
                SubmittedAtUtc = DateTime.UtcNow.AddDays(-examId), GradedAtUtc = score is null ? null : DateTime.UtcNow
            });
            if (release)
            {
                var exam = await db.Exams.SingleAsync(e => e.Id == examId);
                exam.ResultsReleasedAtUtc ??= DateTime.UtcNow;
            }
            return await db.SaveChangesAsync();
        });
}
