using EduTracking.Domain;
using EduTracking.Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace EduTracking.Application.Teaching;

/// <summary>
/// Exams a teacher sets. An exam belongs to a subject and grade rather than to one class, so
/// the students expected to sit it are the teacher's current students in classes of that
/// subject and grade - the same rule the student portal uses for "upcoming exams".
/// </summary>
public sealed class TeacherExamSupport(IApplicationDbContext db)
{
    public const int MaxFeedbackLength = 2000;

    public const int MaxGradeLength = 5;

    /// <summary>Puts the subject list and topbar details back on a form being redisplayed.</summary>
    public async Task<ExamFormViewModel> FillAsync(Guid teacherId, ExamFormViewModel form, string currentUserName)
    {
        form.CurrentUserName = currentUserName;
        form.Subjects = await db.TeacherSubjectLineAsync(teacherId);
        form.ZoneName = (await db.TeacherClockAsync(teacherId)).ZoneName;
        var keep = await CurrentSubjectAsync(form.Id);
        form.AvailableSubjects = await db.TeacherSubjects
            .Where(ts => ts.TeacherId == teacherId && (ts.Subject.IsActive || ts.SubjectId == keep))
            .OrderBy(ts => IsArabic ? ts.Subject.NameAr ?? ts.Subject.Name : ts.Subject.Name)
            .Select(ts => new SubjectChoice(ts.SubjectId, IsArabic ? ts.Subject.NameAr ?? ts.Subject.Name : ts.Subject.Name))
            .ToListAsync();

        if (form.Id > 0)
        {
            form.HasMarks = await db.ExamAttempts.AnyAsync(a => a.ExamId == form.Id && a.Score != null);
        }

        return form;
    }

    // ---------- rules ----------

    /// <summary>The teacher's current students in classes of this subject and grade.</summary>
    internal IQueryable<Student> ExpectedStudents(Guid teacherId, int subjectId, GradeLevel grade) =>
        db.Students.Where(s => s.User.IsActive && db.ClassGroupMembers.Any(m => m.StudentId == s.UserId
            && m.Status == MemberStatus.Active
            && m.ClassGroup.TeacherId == teacherId
            && m.ClassGroup.SubjectId == subjectId
            && m.ClassGroup.GradeLevel == grade));

    /// <summary>Anyone already on the sheet, plus the teacher's current students in any class.</summary>
    internal async Task<HashSet<Guid>> AllowedStudentsAsync(Guid teacherId, Exam exam)
    {
        var current = await db.ClassGroupMembers
            .Where(m => m.ClassGroup.TeacherId == teacherId && m.Status == MemberStatus.Active)
            .Select(m => m.StudentId)
            .ToListAsync();
        var onSheet = await db.ExamAttempts.Where(a => a.ExamId == exam.Id).Select(a => a.StudentId).ToListAsync();
        return [.. current, .. onSheet];
    }

    internal async Task<(Exam? Exam, string? Error)> MarkableExamAsync(Guid teacherId, int examId)
    {
        var exam = await db.Exams.FirstOrDefaultAsync(e => e.Id == examId && e.CreatedByTeacherId == teacherId);
        if (exam is null)
        {
            return (null, T("That exam no longer exists."));
        }

        if (!exam.IsPublished)
        {
            return (null, T("Publish the exam before marking it."));
        }

        if (exam.ScheduledAtUtc > DateTime.UtcNow)
        {
            return (null, T("Marking opens once the exam has started."));
        }

        return (exam, null);
    }

    // ---------- form rules ----------

    /// <summary>The saved subject of the exam being edited, which stays allowed if deactivated since.</summary>
    internal async Task<int?> CurrentSubjectAsync(int examId) =>
        examId > 0 ? await db.Exams.Where(e => e.Id == examId).Select(e => (int?)e.SubjectId).FirstOrDefaultAsync() : null;

    internal async Task<(DateTime? WhenUtc, string? Error)> ValidateAsync(Guid teacherId, ExamFormViewModel form)
    {
        if (string.IsNullOrWhiteSpace(form.Title))
        {
            return (null, T("Give the exam a title."));
        }

        var keep = await CurrentSubjectAsync(form.Id);
        if (!await db.TeacherSubjects.AnyAsync(ts => ts.TeacherId == teacherId && ts.SubjectId == form.SubjectId
                && (ts.Subject.IsActive || ts.SubjectId == keep)))
        {
            return (null, T("Pick one of the subjects you are assigned to teach."));
        }

        if (!Enum.IsDefined(form.GradeLevel))
        {
            return (null, T("Pick a grade."));
        }

        if (form.TotalMarks <= 0 || form.PassMarks < 0 || form.PassMarks > form.TotalMarks)
        {
            return (null, T("The pass mark must be between 0 and the total marks."));
        }

        if (form.Date is not { } date || form.StartTime is not { } time)
        {
            return (null, T("Pick the date and start time of the exam."));
        }

        var clock = await db.TeacherClockAsync(teacherId);
        if (!clock.Exists(date, time))
        {
            return (null, T("{0:HH:mm} does not exist on {1:MMM d} in {2} because the clocks change. Pick another time.", time, date, Ui.ZoneLabel(clock.ZoneName)));
        }

        return (clock.ToUtc(date, time), null);
    }

    internal static DateTime Local(WallClock clock, DateTime utc)
    {
        var (date, time) = clock.ToLocal(utc);
        return date.ToDateTime(time);
    }
}
