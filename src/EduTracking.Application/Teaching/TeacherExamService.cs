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
    public const int MaxFeedbackLength = 2000;
    public const int MaxGradeLength = 5;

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
                Subject = IsArabic ? e.Subject.NameAr ?? e.Subject.Name : e.Subject.Name,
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
                Marked = e.Attempts.Count(a => a.Score != null),
                Released = e.ResultsReleasedAtUtc != null
            })
            .ToListAsync();

        var rows = exams.Select(e => new
        {
            e.ScheduledAtUtc,
            Row = new TeacherExamRow(e.Id, e.Title, e.Subject, e.GradeLevel,
                e.ScheduledAtUtc is { } at ? Local(clock, at) : null,
                e.DurationMinutes, e.TotalMarks, e.IsPublished, Math.Max(e.Expected, e.Marked), e.Marked, e.Released)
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
            ? T("Exam created. Your students can see it under their upcoming exams.")
            : T("Exam saved as a draft. Students will not see it until you publish it."));
    }

    public async Task<GroupResult> UpdateAsync(Guid teacherId, ExamFormViewModel form)
    {
        var exam = await db.Exams.FirstOrDefaultAsync(e => e.Id == form.Id && e.CreatedByTeacherId == teacherId);
        if (exam is null)
        {
            return GroupResult.Fail(T("That exam no longer exists."));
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
                return GroupResult.Fail(T("Marks have been entered, so the subject, grade, total and pass mark can no longer change."));
            }

            if (!form.IsPublished)
            {
                return GroupResult.Fail(T("Marks have been entered, so the exam must stay published."));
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
        return GroupResult.Ok(exam.Id, T("Exam updated."));
    }

    public async Task<GroupResult> DeleteAsync(Guid teacherId, int id)
    {
        var exam = await db.Exams.FirstOrDefaultAsync(e => e.Id == id && e.CreatedByTeacherId == teacherId);
        if (exam is null)
        {
            return GroupResult.Fail(T("That exam no longer exists."));
        }

        if (await db.ExamAttempts.AnyAsync(a => a.ExamId == id && a.Score != null))
        {
            return GroupResult.Fail(T("Marks have been entered for this exam, so it cannot be deleted."));
        }

        db.Exams.Remove(exam);
        await db.SaveChangesAsync();
        return GroupResult.Ok(0, T("Exam deleted."));
    }

    // ---------- marking ----------

    public async Task<GradebookViewModel?> GetGradebookAsync(Guid teacherId, int examId, string currentUserName)
    {
        var exam = await db.Exams
            .AsNoTracking()
            .Where(e => e.Id == examId && e.CreatedByTeacherId == teacherId)
            .Select(e => new
            {
                e.Id, e.Title, Subject = IsArabic ? e.Subject.NameAr ?? e.Subject.Name : e.Subject.Name, e.SubjectId, e.GradeLevel, e.ScheduledAtUtc,
                e.TotalMarks, e.PassMarks, e.IsPublished, e.ResultsReleasedAtUtc
            })
            .FirstOrDefaultAsync();

        if (exam is null)
        {
            return null;
        }

        var clock = await db.TeacherClockAsync(teacherId);
        var expected = await ExpectedStudents(teacherId, exam.SubjectId, exam.GradeLevel)
            .Select(s => new { s.UserId, s.User.FullName, s.GradeLevel })
            .ToListAsync();

        var attempts = await db.ExamAttempts
            .AsNoTracking()
            .Where(a => a.ExamId == examId)
            .Select(a => new { a.StudentId, a.Student.User.FullName, a.Student.GradeLevel, a.Score, a.Grade, a.TeacherFeedback })
            .ToListAsync();

        var rows = expected
            .Select(s => (s.UserId, s.FullName, s.GradeLevel))
            .Concat(attempts.Where(a => expected.All(e => e.UserId != a.StudentId)).Select(a => (UserId: a.StudentId, a.FullName, a.GradeLevel)))
            .Select(s =>
            {
                var attempt = attempts.FirstOrDefault(a => a.StudentId == s.UserId);
                return new GradebookRow(s.UserId, s.FullName, s.GradeLevel, expected.Any(e => e.UserId == s.UserId),
                    attempt?.Score, attempt?.Grade, attempt?.TeacherFeedback);
            })
            .OrderBy(r => r.Name)
            .ToList();

        var others = await db.ClassGroupMembers
            .AsNoTracking()
            .Where(m => m.ClassGroup.TeacherId == teacherId && m.Status == MemberStatus.Active)
            .Select(m => new { m.StudentId, m.Student.User.FullName })
            .Distinct()
            .ToListAsync();

        return new GradebookViewModel
        {
            CurrentUserName = currentUserName,
            Subjects = await db.TeacherSubjectLineAsync(teacherId),
            ExamId = exam.Id,
            Title = exam.Title,
            Subject = exam.Subject,
            GradeLevel = exam.GradeLevel,
            WhenLocal = exam.ScheduledAtUtc is { } at ? Local(clock, at) : null,
            TotalMarks = exam.TotalMarks,
            PassMarks = exam.PassMarks,
            IsPublished = exam.IsPublished,
            HasStarted = exam.ScheduledAtUtc is null || exam.ScheduledAtUtc <= DateTime.UtcNow,
            ResultsReleasedLocal = exam.ResultsReleasedAtUtc is { } released ? Local(clock, released) : null,
            Rows = rows,
            OtherStudents = [.. others
                .Where(o => rows.All(r => r.StudentId != o.StudentId))
                .OrderBy(o => o.FullName)
                .Select(o => new StudentChoice(o.StudentId, o.FullName))]
        };
    }

    /// <summary>
    /// Saves scores, letter grades and feedback. An empty score leaves the student unmarked.
    /// Marks can be corrected after release; students then see the corrected mark.
    /// </summary>
    public async Task<GroupResult> SaveMarksAsync(Guid teacherId, int examId, IReadOnlyList<MarkInput> rows)
    {
        var (exam, error) = await MarkableExamAsync(teacherId, examId);
        if (exam is null)
        {
            return GroupResult.Fail(error!);
        }

        var allowed = await AllowedStudentsAsync(teacherId, exam);

        foreach (var row in rows)
        {
            if (!allowed.Contains(row.StudentId))
            {
                return GroupResult.Fail(T("One of the students is not one of yours."));
            }

            if (row.Score is { } score && (score < 0 || score > exam.TotalMarks))
            {
                return GroupResult.Fail(T("Scores must be between 0 and {0:0.##}.", exam.TotalMarks));
            }

            if (row.LetterGrade?.Trim().Length > MaxGradeLength)
            {
                return GroupResult.Fail(T("Keep letter grades to {0} characters.", MaxGradeLength));
            }

            if (row.Feedback?.Trim().Length > MaxFeedbackLength)
            {
                return GroupResult.Fail(T("Keep feedback to {0} characters.", MaxFeedbackLength));
            }
        }

        var attempts = await db.ExamAttempts.Where(a => a.ExamId == examId).ToDictionaryAsync(a => a.StudentId);
        var now = DateTime.UtcNow;

        foreach (var row in rows.DistinctBy(r => r.StudentId))
        {
            var grade = string.IsNullOrWhiteSpace(row.LetterGrade) ? null : row.LetterGrade.Trim().ToUpperInvariant();
            var feedback = string.IsNullOrWhiteSpace(row.Feedback) ? null : row.Feedback.Trim();

            if (!attempts.TryGetValue(row.StudentId, out var attempt))
            {
                if (row.Score is null && grade is null && feedback is null)
                {
                    continue;
                }

                attempt = new ExamAttempt { ExamId = examId, StudentId = row.StudentId, SubmittedAtUtc = exam.ScheduledAtUtc ?? now };
                db.ExamAttempts.Add(attempt);
                attempts[row.StudentId] = attempt;
            }

            attempt.Score = row.Score is { } s ? decimal.Round(s, 2) : null;
            attempt.Grade = grade;
            attempt.TeacherFeedback = feedback;
            attempt.GradedByUserId = row.Score is null ? null : teacherId;
            attempt.GradedAtUtc = row.Score is null ? null : now;
        }

        await db.SaveChangesAsync();

        var marked = attempts.Values.Count(a => a.Score is not null);
        return GroupResult.Ok(examId, exam.ResultsReleasedAtUtc is null
            ? T("Marks saved ({0} marked). Students see them once you release the results.", marked)
            : T("Marks saved ({0} marked). Students see the changes straight away.", marked));
    }

    /// <summary>Adds one of the teacher's other students who also sat this exam.</summary>
    public async Task<GroupResult> AddStudentAsync(Guid teacherId, int examId, Guid studentId)
    {
        var (exam, error) = await MarkableExamAsync(teacherId, examId);
        if (exam is null)
        {
            return GroupResult.Fail(error!);
        }

        if (!(await AllowedStudentsAsync(teacherId, exam)).Contains(studentId))
        {
            return GroupResult.Fail(T("Only your own students can be added."));
        }

        if (await db.ExamAttempts.AnyAsync(a => a.ExamId == examId && a.StudentId == studentId))
        {
            return GroupResult.Fail(T("That student is already on the sheet."));
        }

        db.ExamAttempts.Add(new ExamAttempt { ExamId = examId, StudentId = studentId, SubmittedAtUtc = exam.ScheduledAtUtc });
        await db.SaveChangesAsync();
        return GroupResult.Ok(examId, T("Student added to the sheet."));
    }

    /// <summary>Shows the marks to students, or hides them again.</summary>
    public async Task<GroupResult> SetResultsReleasedAsync(Guid teacherId, int examId, bool released)
    {
        var (exam, error) = await MarkableExamAsync(teacherId, examId);
        if (exam is null)
        {
            return GroupResult.Fail(error!);
        }

        if (released)
        {
            if (!await db.ExamAttempts.AnyAsync(a => a.ExamId == examId && a.Score != null))
            {
                return GroupResult.Fail(T("Enter at least one mark before releasing the results."));
            }

            exam.ResultsReleasedAtUtc ??= DateTime.UtcNow;
        }
        else
        {
            exam.ResultsReleasedAtUtc = null;
        }

        await db.SaveChangesAsync();
        return GroupResult.Ok(examId, released
            ? T("Results released. Students can see their marks under Reports & Marks.")
            : T("Results hidden from students again."));
    }

    // ---------- rules ----------

    /// <summary>The teacher's current students in classes of this subject and grade.</summary>
    private IQueryable<Student> ExpectedStudents(Guid teacherId, int subjectId, GradeLevel grade) =>
        db.Students.Where(s => s.User.IsActive && db.ClassGroupMembers.Any(m => m.StudentId == s.UserId
            && m.Status == MemberStatus.Active
            && m.ClassGroup.TeacherId == teacherId
            && m.ClassGroup.SubjectId == subjectId
            && m.ClassGroup.GradeLevel == grade));

    /// <summary>Anyone already on the sheet, plus the teacher's current students in any class.</summary>
    private async Task<HashSet<Guid>> AllowedStudentsAsync(Guid teacherId, Exam exam)
    {
        var current = await db.ClassGroupMembers
            .Where(m => m.ClassGroup.TeacherId == teacherId && m.Status == MemberStatus.Active)
            .Select(m => m.StudentId)
            .ToListAsync();
        var onSheet = await db.ExamAttempts.Where(a => a.ExamId == exam.Id).Select(a => a.StudentId).ToListAsync();
        return [.. current, .. onSheet];
    }

    private async Task<(Exam? Exam, string? Error)> MarkableExamAsync(Guid teacherId, int examId)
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
    private async Task<int?> CurrentSubjectAsync(int examId) =>
        examId > 0 ? await db.Exams.Where(e => e.Id == examId).Select(e => (int?)e.SubjectId).FirstOrDefaultAsync() : null;

    private async Task<(DateTime? WhenUtc, string? Error)> ValidateAsync(Guid teacherId, ExamFormViewModel form)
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

    private static DateTime Local(WallClock clock, DateTime utc)
    {
        var (date, time) = clock.ToLocal(utc);
        return date.ToDateTime(time);
    }
}
