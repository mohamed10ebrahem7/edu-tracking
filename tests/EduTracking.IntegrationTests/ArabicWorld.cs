using EduTracking.Application.Booking;
using EduTracking.Application.Students;
using EduTracking.Domain;
using EduTracking.Domain.Common;

namespace EduTracking.IntegrationTests;

/// <summary>
/// A school with Arabic data in every corner a page can show: classes joined and requested,
/// past meetings with attendance and a report, released marks, a private session and an
/// invitation, a parent with children. Any Latin word on an Arabic page is then UI text that
/// was not translated (usernames aside, which are Latin by design).
/// </summary>
public sealed record ArabicWorld(
    int Math, Guid Teacher, Guid Student, Guid Friend, Guid Parent,
    int JoinedClass, int OpenClass, int RequestedClass, int PrivateGroup, int Exam)
{
    public static readonly string[] UserNames = ["teacher1", "student1", "friend1", "parent1", "admin1"];

    public static async Task<ArabicWorld> CreateAsync(WebApp web)
    {
        var app = web.Data;
        var math = await Seed.SubjectAsync(app, "الرياضيات", "MATH");
        var teacher = await Seed.TeacherAsync(app, math, "عمر حسن",
            t => { t.HourlyRate = 150; t.Bio = "معلم رياضيات بخبرة عشر سنوات."; }, "teacher1");
        var student = await Seed.StudentAsync(app, "سارة علي", GradeLevel.Grade7, u => u.UserName = "student1");
        var friend = await Seed.StudentAsync(app, "منى أحمد", GradeLevel.Grade7, u => u.UserName = "friend1");
        var parent = await Seed.ParentAsync(app, "هدى محمود", "parent1", student);
        await app.Db(db =>
        {
            foreach (var s in db.Students)
            {
                s.School = "مدرسة القاهرة";
            }
            return db.SaveChangesAsync();
        });

        var start = Seed.Tomorrow();
        var joined = await Seed.ClassAsync(app, teacher, math, start, start.DayOfWeek, title: "مجموعة الجبر", weeks: 8);
        await Classroom.JoinAsync(app, student, joined);
        await Classroom.ShiftIntoPastAsync(app, joined, 3);
        var sessions = await Classroom.SessionIdsAsync(app, joined);
        await Classroom.MarkAsync(app, sessions[0], student, AttendanceStatus.Present, 5, "عمل ممتاز");
        await Classroom.MarkAsync(app, sessions[1], student, AttendanceStatus.Late, 4, "تأخرت قليلًا");
        await Classroom.MarkAsync(app, sessions[2], student, AttendanceStatus.Absent);
        await Classroom.ReportAsync(app, sessions[0], "المعادلات من الدرجة الأولى", "تمارين صفحة 12");

        var open = await Seed.ClassAsync(app, teacher, math, start.AddDays(1), start.AddDays(1).DayOfWeek, title: "مراجعة الهندسة", hour: 10);
        var requested = await Seed.ClassAsync(app, teacher, math, start.AddDays(2), start.AddDays(2).DayOfWeek, title: "مجموعة الكسور", hour: 12);
        var asked = await app.Service<StudentClassService, EduTracking.Application.Teaching.GroupResult>(s =>
            s.RequestToJoinAsync(student, requested, "أريد الانضمام", student));
        Assert.True(asked.Succeeded, asked.Error);

        var exam = await Classroom.ExamAsync(app, teacher, math, "اختبار الشهر الأول", DateTime.UtcNow.AddDays(-7));
        await Classroom.MarkExamAsync(app, exam, student, 42, "جيد", "راجع الكسور");
        await Classroom.ExamAsync(app, teacher, math, "اختبار نهاية الفصل", DateTime.UtcNow.AddDays(10));

        // The session's title is written in the booker's language, as a booking from an Arabic page would.
        var clock = new WallClock(Seed.Zone);
        System.Globalization.CultureInfo.CurrentUICulture = new System.Globalization.CultureInfo("ar");
        var booked = await app.Service<PrivateBookingService, BookingResult>(s => s.BookAsync(
            new BookingCommand(teacher, clock.ToUtc(start.AddDays(3), new TimeOnly(18, 0)), math, [friend], friend, "حصة مراجعة")
            { InviteUserNames = ["student1"] }));
        Assert.True(booked.Succeeded, booked.Error);

        return new ArabicWorld(math, teacher, student, friend, parent, joined, open, requested, booked.GroupId, exam);
    }
}
