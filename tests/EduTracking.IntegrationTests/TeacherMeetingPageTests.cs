using System.Net;
using EduTracking.Domain;

namespace EduTracking.IntegrationTests;

public sealed class TeacherMeetingPageTests : IDisposable
{
    private readonly WebApp web = new();

    public void Dispose() => web.Dispose();

    [Fact]
    public async Task Teacher_cancels_a_meeting_from_its_page_and_the_student_sees_it()
    {
        var math = await Seed.SubjectAsync(web.Data);
        var teacher = await Seed.TeacherAsync(web.Data, math, "Omar Hassan");
        var day = Seed.Tomorrow();
        var algebra = await Seed.ClassAsync(web.Data, teacher, math, day, day.DayOfWeek, title: "Algebra");
        var student = await Seed.StudentAsync(web.Data, "Sara Ali");
        await Classroom.JoinAsync(web.Data, student, algebra);
        var first = (await Classroom.SessionIdsAsync(web.Data, algebra))[0];

        var teacherBrowser = await web.SignInAsync("omar.hassan");
        var grid = await teacherBrowser.GetStringAsync($"/Teacher/Schedule?week={day:yyyy-MM-dd}");
        Assert.Contains($"/Teacher/Meeting/{first}", grid);

        var page = await teacherBrowser.GetStringAsync($"/Teacher/Meeting/{first}");
        Assert.Contains("Sara Ali", page);
        await PageSnapshot.SaveAsync(teacherBrowser, $"/Teacher/Meeting/{first}", "teacher-meeting");

        await teacherBrowser.PostFormAsync($"/Teacher/Meeting/{first}", $"/Teacher/SetMeetingLink/{first}",
            new() { ["meetingUrl"] = "https://meet.example.com/algebra" });
        var cancel = await teacherBrowser.PostFormAsync($"/Teacher/Meeting/{first}", $"/Teacher/CancelMeeting/{first}",
            new() { ["reason"] = "School trip" });
        Assert.Equal(HttpStatusCode.Redirect, cancel.StatusCode);
        Assert.Contains("Cancelled.", await teacherBrowser.GetStringAsync($"/Teacher/Meeting/{first}"));
        Assert.Contains("Cancelled", await teacherBrowser.GetStringAsync($"/Teacher/Group/{algebra}"));
        await PageSnapshot.SaveAsync(teacherBrowser, $"/Teacher/Meeting/{first}", "teacher-meeting-cancelled");

        var studentBrowser = await web.SignInAsync("sara.ali");
        var schedule = await studentBrowser.GetStringAsync($"/Student/Schedule?week={day:yyyy-MM-dd}");
        Assert.Contains("School trip", schedule);
    }

    [Fact]
    public async Task Another_teachers_meeting_is_not_found()
    {
        var math = await Seed.SubjectAsync(web.Data);
        var owner = await Seed.TeacherAsync(web.Data, math, "Omar Hassan");
        await Seed.TeacherAsync(web.Data, math, "Nour Adel");
        var algebra = await Seed.ClassAsync(web.Data, owner, math, Seed.Tomorrow(), Seed.Tomorrow().DayOfWeek);
        var first = (await Classroom.SessionIdsAsync(web.Data, algebra))[0];

        var other = await web.SignInAsync("nour.adel");

        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync($"/Teacher/Meeting/{first}")).StatusCode);
    }
}

public sealed class TeacherAttendancePageTests : IDisposable
{
    private readonly WebApp web = new();

    public void Dispose() => web.Dispose();

    [Fact]
    public async Task Teacher_takes_attendance_through_the_form_and_the_student_sees_it()
    {
        var math = await Seed.SubjectAsync(web.Data);
        var teacher = await Seed.TeacherAsync(web.Data, math, "Omar Hassan");
        var algebra = await Seed.ClassAsync(web.Data, teacher, math, Seed.Tomorrow(), Seed.Tomorrow().DayOfWeek, title: "Algebra");
        var student = await Seed.StudentAsync(web.Data, "Sara Ali");
        await Classroom.JoinAsync(web.Data, student, algebra);
        await Classroom.ShiftIntoPastAsync(web.Data, algebra, 1);
        var first = (await Classroom.SessionIdsAsync(web.Data, algebra))[0];

        var teacherBrowser = await web.SignInAsync("omar.hassan");
        Assert.Contains("Save attendance", await teacherBrowser.GetStringAsync($"/Teacher/Meeting/{first}"));

        var saved = await teacherBrowser.PostFormAsync($"/Teacher/Meeting/{first}", $"/Teacher/SaveAttendance/{first}", new()
        {
            ["rows[0].StudentId"] = student.ToString(),
            ["rows[0].Attendance"] = "Late",
            ["rows[0].MinutesAttended"] = "45",
            ["rows[0].Rating"] = "4",
            ["rows[0].Comment"] = "Good effort after a late start",
            ["rows[0].VisibleToParent"] = "true"
        });
        Assert.Equal(System.Net.HttpStatusCode.Redirect, saved.StatusCode);

        var page = await teacherBrowser.GetStringAsync($"/Teacher/Meeting/{first}");
        Assert.Contains("1 of 1 marked", page);
        Assert.Contains("Completed", page);
        await PageSnapshot.SaveAsync(teacherBrowser, $"/Teacher/Meeting/{first}", "teacher-attendance");

        var studentBrowser = await web.SignInAsync("sara.ali");
        var history = await studentBrowser.GetStringAsync("/Student/History");
        Assert.Contains("Good effort after a late start", history);
        Assert.Contains("Late", history);
    }
}

public sealed class TeacherReportPageTests : IDisposable
{
    private readonly WebApp web = new();

    public void Dispose() => web.Dispose();

    [Fact]
    public async Task Teacher_writes_the_report_and_the_student_reads_it()
    {
        var math = await Seed.SubjectAsync(web.Data);
        var teacher = await Seed.TeacherAsync(web.Data, math, "Omar Hassan");
        var algebra = await Seed.ClassAsync(web.Data, teacher, math, Seed.Tomorrow(), Seed.Tomorrow().DayOfWeek, title: "Algebra");
        var student = await Seed.StudentAsync(web.Data, "Sara Ali");
        await Classroom.JoinAsync(web.Data, student, algebra);
        await Classroom.ShiftIntoPastAsync(web.Data, algebra, 1);
        var first = (await Classroom.SessionIdsAsync(web.Data, algebra))[0];

        var teacherBrowser = await web.SignInAsync("omar.hassan");
        await teacherBrowser.PostFormAsync($"/Teacher/Meeting/{first}", $"/Teacher/SaveReport/{first}", new()
        {
            ["topicsCovered"] = "Ratios and proportions",
            ["homework"] = "Worksheet 3"
        });
        Assert.Contains("Update report", await teacherBrowser.GetStringAsync($"/Teacher/Meeting/{first}"));
        await PageSnapshot.SaveAsync(teacherBrowser, $"/Teacher/Meeting/{first}", "teacher-report");

        var studentBrowser = await web.SignInAsync("sara.ali");
        var history = await studentBrowser.GetStringAsync("/Student/History");
        Assert.Contains("Ratios and proportions", history);
        Assert.Contains("Worksheet 3", history);
    }
}

public sealed class TeacherClassesPageTests : IDisposable
{
    private readonly WebApp web = new();

    public void Dispose() => web.Dispose();

    [Fact]
    public async Task My_classes_page_links_unfinished_meetings_to_their_page()
    {
        var math = await Seed.SubjectAsync(web.Data);
        var teacher = await Seed.TeacherAsync(web.Data, math, "Omar Hassan");
        var algebra = await Seed.ClassAsync(web.Data, teacher, math, Seed.Tomorrow(), Seed.Tomorrow().DayOfWeek, title: "Algebra", weeks: 6);
        var student = await Seed.StudentAsync(web.Data, "Sara Ali");
        await Classroom.JoinAsync(web.Data, student, algebra);
        await Classroom.ShiftIntoPastAsync(web.Data, algebra, 2);
        var first = (await Classroom.SessionIdsAsync(web.Data, algebra))[0];

        var browser = await web.SignInAsync("omar.hassan");
        var html = await browser.GetStringAsync("/Teacher/Classes");

        Assert.Contains("Running classes (1)", html);
        Assert.Contains("Needs attention (2)", html);
        Assert.Contains($"/Teacher/Meeting/{first}", html);
        Assert.Contains("href=\"/Teacher/Classes\"", html);
        await PageSnapshot.SaveAsync(browser, "/Teacher/Classes", "teacher-classes");
    }
}

public sealed class TeacherExamPageTests : IDisposable
{
    private readonly WebApp web = new();

    public void Dispose() => web.Dispose();

    [Fact]
    public async Task Teacher_creates_an_exam_through_the_form()
    {
        var math = await Seed.SubjectAsync(web.Data);
        var teacher = await Seed.TeacherAsync(web.Data, math, "Omar Hassan");
        var algebra = await Seed.ClassAsync(web.Data, teacher, math, Seed.Tomorrow(), Seed.Tomorrow().DayOfWeek, title: "Algebra");
        var student = await Seed.StudentAsync(web.Data, "Sara Ali");
        await Classroom.JoinAsync(web.Data, student, algebra);
        var browser = await web.SignInAsync("omar.hassan");

        var created = await browser.PostFormAsync("/Teacher/CreateExam", "/Teacher/CreateExam", new()
        {
            ["Title"] = "Fractions quiz",
            ["SubjectId"] = math.ToString(),
            ["GradeLevel"] = "Grade7",
            ["TotalMarks"] = "20",
            ["PassMarks"] = "10",
            ["Date"] = Seed.Tomorrow().AddDays(7).ToString("yyyy-MM-dd"),
            ["StartTime"] = "11:00",
            ["DurationMinutes"] = "30",
            ["IsPublished"] = "true"
        });
        Assert.Equal(System.Net.HttpStatusCode.Redirect, created.StatusCode);

        var list = await browser.GetStringAsync("/Teacher/Exams");
        Assert.Contains("Fractions quiz", list);
        Assert.Contains("Published", list);
        await PageSnapshot.SaveAsync(browser, "/Teacher/Exams", "teacher-exams");
        await PageSnapshot.SaveAsync(browser, "/Teacher/CreateExam", "teacher-exam-form");

        var studentBrowser = await web.SignInAsync("sara.ali");
        Assert.Contains("Fractions quiz", await studentBrowser.GetStringAsync("/Student/Reports"));
    }
}

public sealed class TeacherGradebookPageTests : IDisposable
{
    private readonly WebApp web = new();

    public void Dispose() => web.Dispose();

    [Fact]
    public async Task Teacher_marks_and_releases_and_the_student_sees_the_result()
    {
        var math = await Seed.SubjectAsync(web.Data);
        var teacher = await Seed.TeacherAsync(web.Data, math, "Omar Hassan");
        var algebra = await Seed.ClassAsync(web.Data, teacher, math, Seed.Tomorrow(), Seed.Tomorrow().DayOfWeek, title: "Algebra");
        var student = await Seed.StudentAsync(web.Data, "Sara Ali");
        await Classroom.JoinAsync(web.Data, student, algebra);
        var examId = await Classroom.ExamAsync(web.Data, teacher, math, "Fractions quiz", DateTime.UtcNow.AddHours(-2), total: 20, pass: 10);

        var browser = await web.SignInAsync("omar.hassan");
        await browser.PostFormAsync($"/Teacher/Gradebook/{examId}", $"/Teacher/SaveMarks/{examId}", new()
        {
            ["rows[0].StudentId"] = student.ToString(),
            ["rows[0].Score"] = "17",
            ["rows[0].LetterGrade"] = "A",
            ["rows[0].Feedback"] = "Neat working"
        });

        var studentBrowser = await web.SignInAsync("sara.ali");
        Assert.DoesNotContain("Neat working", await studentBrowser.GetStringAsync("/Student/Reports"));

        await browser.PostFormAsync($"/Teacher/Gradebook/{examId}", $"/Teacher/ReleaseResults/{examId}", new());
        var sheet = await browser.GetStringAsync($"/Teacher/Gradebook/{examId}");
        Assert.Contains("Results out since", sheet);
        await PageSnapshot.SaveAsync(browser, $"/Teacher/Gradebook/{examId}", "teacher-gradebook");

        var reports = await studentBrowser.GetStringAsync("/Student/Reports");
        Assert.Contains("Neat working", reports);
        Assert.Contains("85%", reports);
    }
}

public sealed class TeacherStudentsPageTests : IDisposable
{
    private readonly WebApp web = new();

    public void Dispose() => web.Dispose();

    [Fact]
    public async Task Students_pages_render_and_other_teachers_students_are_not_found()
    {
        var math = await Seed.SubjectAsync(web.Data);
        var teacher = await Seed.TeacherAsync(web.Data, math, "Omar Hassan");
        await Seed.TeacherAsync(web.Data, math, "Nour Adel");
        var algebra = await Seed.ClassAsync(web.Data, teacher, math, Seed.Tomorrow(), Seed.Tomorrow().DayOfWeek, title: "Algebra", weeks: 6);
        var student = await Seed.StudentAsync(web.Data, "Sara Ali");
        await Classroom.JoinAsync(web.Data, student, algebra);
        await Classroom.ShiftIntoPastAsync(web.Data, algebra, 3);
        var sessions = await Classroom.SessionIdsAsync(web.Data, algebra);
        await Classroom.MarkAsync(web.Data, sessions[0], student, AttendanceStatus.Present, 4, "Focused");
        await Classroom.MarkAsync(web.Data, sessions[1], student, AttendanceStatus.Late, 3);
        await Classroom.MarkAsync(web.Data, sessions[2], student, AttendanceStatus.Present, 5, "Excellent");
        var exam = await Classroom.ExamAsync(web.Data, teacher, math, "Fractions quiz", DateTime.UtcNow.AddDays(-2), total: 20, pass: 10);
        await Classroom.MarkExamAsync(web.Data, exam, student, 18, "A");

        var browser = await web.SignInAsync("omar.hassan");
        var list = await browser.GetStringAsync("/Teacher/Students");
        Assert.Contains("Sara Ali", list);
        Assert.Contains("100%", list);
        await PageSnapshot.SaveAsync(browser, "/Teacher/Students", "teacher-students");

        var detail = await browser.GetStringAsync($"/Teacher/Student/{student}");
        Assert.Contains("Excellent", detail);
        Assert.Contains("Fractions quiz", detail);
        await PageSnapshot.SaveAsync(browser, $"/Teacher/Student/{student}", "teacher-student");

        var other = await web.SignInAsync("nour.adel");
        Assert.Equal(System.Net.HttpStatusCode.NotFound, (await other.GetAsync($"/Teacher/Student/{student}")).StatusCode);
    }
}
