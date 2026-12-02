using EduTracking.Domain;
using EduTracking.Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace EduTracking.Application.Teaching;

/// <summary>
/// Exams a teacher sets. An exam belongs to a subject and grade rather than to one class, so
/// the students expected to sit it are the teacher's current students in classes of that
/// subject and grade - the same rule the student portal uses for "upcoming exams".
/// </summary>
public class TeacherExamService(IApplicationDbContext db)
{
    // ---------- list ----------

    public async Task<TeacherExamsViewModel> ListAsync(Guid teacherId, string currentUserName)
    {
        var clock = await db.TeacherClockAsync(teacherId);
        var now = DateTime.UtcNow;

        var exams = await db.Exams
            .AsNoTracking()
            .Where(e => e.CreatedByTeacherId == teacherId)
            .Select(e => new
            {
                e.Id,
                e.Title,
                Subject = e.Subject.Name,
                e.GradeLevel,
                e.ScheduledAtUtc,
                e.DurationMinutes,
                e.TotalMarks,
                e.IsPublished,
                Expected = db.ClassGroupMembers
                    .Where(m => m.Status == MemberStatus.Active
                        && m.ClassGroup.TeacherId == teacherId
                        && m.ClassGroup.SubjectId == e.SubjectId
                        && m.ClassGroup.GradeLevel == e.GradeLevel)
                    .Select(m => m.StudentId)
                    .Distinct()
                    .Count(),
                Marked = e.Attempts.Count(a => a.Score != null)
            })
            .ToListAsync();

        var rows = exams.Select(e => new
        {
            e.ScheduledAtUtc,
            Row = new TeacherExamRow(e.Id, e.Title, e.Subject, e.GradeLevel,
                e.ScheduledAtUtc is { } at ? Local(clock, at) : null,
                e.DurationMinutes, e.TotalMarks, e.IsPublished, Math.Max(e.Expected, e.Marked), e.Marked)
        }).ToList();

        return new TeacherExamsViewModel
        {
            CurrentUserName = currentUserName,
            Subjects = await db.TeacherSubjectLineAsync(teacherId),
            ZoneName = clock.ZoneName,
            Upcoming = [.. rows.Where(r => r.ScheduledAtUtc is null || r.ScheduledAtUtc > now).OrderBy(r => r.ScheduledAtUtc).Select(r => r.Row)],
            Past = [.. rows.Where(r => r.ScheduledAtUtc <= now).OrderByDescending(r => r.ScheduledAtUtc).Select(r => r.Row)]
        };
    }

    // ---------- forms ----------

    public async Task<ExamFormViewModel> NewFormAsync(Guid teacherId, string currentUserName) =>
        await FillAsync(teacherId, new ExamFormViewModel(), currentUserName);

    public async Task<ExamFormViewModel?> GetForEditAsync(Guid teacherId, int id, string currentUserName)
    {
        var exam = await db.Exams
            .AsNoTracking()
            .Where(e => e.Id == id && e.CreatedByTeacherId == teacherId)
            .Select(e => new
            {
                e.Id, e.Title, e.SubjectId, e.GradeLevel, e.TotalMarks, e.PassMarks, e.ScheduledAtUtc,
                e.DurationMinutes, e.IsPublished, HasMarks = e.Attempts.Any(a => a.Score != null)
            })
            .FirstOrDefaultAsync();

        if (exam is null)
        {
            return null;
        }

        var clock = await db.TeacherClockAsync(teacherId);
        var local = exam.ScheduledAtUtc is { } at ? clock.ToLocal(at) : ((DateOnly, TimeOnly)?)null;

        return await FillAsync(teacherId, new ExamFormViewModel
        {
            Id = exam.Id,
            Title = exam.Title,
            SubjectId = exam.SubjectId,
            GradeLevel = exam.GradeLevel,
            TotalMarks = exam.TotalMarks,
            PassMarks = exam.PassMarks,
            Date = local?.Item1,
            StartTime = local?.Item2,
            DurationMinutes = exam.DurationMinutes,
            IsPublished = exam.IsPublished,
            HasMarks = exam.HasMarks
        }, currentUserName);
    }

    /// <summary>Puts the subject list and topbar details back on a form being redisplayed.</summary>
    public async Task<ExamFormViewModel> FillAsync(Guid teacherId, ExamFormViewModel form, string currentUserName)
    {
        form.CurrentUserName = currentUserName;
        form.Subjects = await db.TeacherSubjectLineAsync(teacherId);
        form.ZoneName = (await db.TeacherClockAsync(teacherId)).ZoneName;
        form.AvailableSubjects = await db.TeacherSubjects
            .Where(ts => ts.TeacherId == teacherId)
            .OrderBy(ts => ts.Subject.Name)
            .Select(ts => new SubjectChoice(ts.SubjectId, ts.Subject.Name))
            .ToListAsync();

        if (form.Id > 0)
        {
            form.HasMarks = await db.ExamAttempts.AnyAsync(a => a.ExamId == form.Id && a.Score != null);
        }

        return form;
    }

    // ---------- create, edit, delete ----------

    public async Task<GroupResult> CreateAsync(Guid teacherId, ExamFormViewModel form)
    {
        var (when, error) = await ValidateAsync(teacherId, form);
        if (error is not null)
        {
            return GroupResult.Fail(error);
        }

        var exam = new Exam
        {
            Title = form.Title.Trim(),
            SubjectId = form.SubjectId,
            CreatedByTeacherId = teacherId,
            GradeLevel = form.GradeLevel,
            Mode = ExamMode.Offline,
            TotalMarks = form.TotalMarks,
            PassMarks = form.PassMarks,
            ScheduledAtUtc = when,
            DurationMinutes = form.DurationMinutes,
            IsPublished = form.IsPublished
        };

        db.Exams.Add(exam);
        await db.SaveChangesAsync();

        return GroupResult.Ok(exam.Id, form.IsPublished
            ? "Exam created. Your students can see it under their upcoming exams."
            : "Exam saved as a draft. Students will not see it until you publish it.");
    }

    public async Task<GroupResult> UpdateAsync(Guid teacherId, ExamFormViewModel form)
    {
        var exam = await db.Exams.FirstOrDefaultAsync(e => e.Id == form.Id && e.CreatedByTeacherId == teacherId);
        if (exam is null)
        {
            return GroupResult.Fail("That exam no longer exists.");
        }

        var (when, error) = await ValidateAsync(teacherId, form);
        if (error is not null)
        {
            return GroupResult.Fail(error);
        }

        if (await db.ExamAttempts.AnyAsync(a => a.ExamId == exam.Id && a.Score != null))
        {
            if (form.TotalMarks != exam.TotalMarks || form.PassMarks != exam.PassMarks
                || form.SubjectId != exam.SubjectId || form.GradeLevel != exam.GradeLevel)
            {
                return GroupResult.Fail("Marks have been entered, so the subject, grade, total and pass mark can no longer change.");
            }

            if (!form.IsPublished)
            {
                return GroupResult.Fail("Marks have been entered, so the exam must stay published.");
            }
        }

        exam.Title = form.Title.Trim();
        exam.SubjectId = form.SubjectId;
        exam.GradeLevel = form.GradeLevel;
        exam.TotalMarks = form.TotalMarks;
        exam.PassMarks = form.PassMarks;
        exam.ScheduledAtUtc = when;
        exam.DurationMinutes = form.DurationMinutes;
        exam.IsPublished = form.IsPublished;

        await db.SaveChangesAsync();
        return GroupResult.Ok(exam.Id, "Exam updated.");
    }

    public async Task<GroupResult> DeleteAsync(Guid teacherId, int id)
    {
        var exam = await db.Exams.FirstOrDefaultAsync(e => e.Id == id && e.CreatedByTeacherId == teacherId);
        if (exam is null)
        {
            return GroupResult.Fail("That exam no longer exists.");
        }

        if (await db.ExamAttempts.AnyAsync(a => a.ExamId == id && a.Score != null))
        {
            return GroupResult.Fail("Marks have been entered for this exam, so it cannot be deleted.");
        }

        db.Exams.Remove(exam);
        await db.SaveChangesAsync();
        return GroupResult.Ok(0, "Exam deleted.");
    }

    // ---------- rules ----------

    private async Task<(DateTime? WhenUtc, string? Error)> ValidateAsync(Guid teacherId, ExamFormViewModel form)
    {
        if (string.IsNullOrWhiteSpace(form.Title))
        {
            return (null, "Give the exam a title.");
        }

        if (!await db.TeacherSubjects.AnyAsync(ts => ts.TeacherId == teacherId && ts.SubjectId == form.SubjectId))
        {
            return (null, "Pick one of the subjects you are assigned to teach.");
        }

        if (!Enum.IsDefined(form.GradeLevel))
        {
            return (null, "Pick a grade.");
        }

        if (form.TotalMarks <= 0 || form.PassMarks < 0 || form.PassMarks > form.TotalMarks)
        {
            return (null, "The pass mark must be between 0 and the total marks.");
        }

        if (form.Date is not { } date || form.StartTime is not { } time)
        {
            return (null, "Pick the date and start time of the exam.");
        }

        var clock = await db.TeacherClockAsync(teacherId);
        if (!clock.Exists(date, time))
        {
            return (null, $"{time:HH\\:mm} does not exist on {date:MMM d} in {clock.ZoneName} because the clocks change. Pick another time.");
        }

        return (clock.ToUtc(date, time), null);
    }

    private static DateTime Local(WallClock clock, DateTime utc)
    {
        var (date, time) = clock.ToLocal(utc);
        return date.ToDateTime(time);
    }
}
