using System.Net;
using EduTracking.Application.Booking;
using EduTracking.Application.Students;
using EduTracking.Application.Teaching;
using EduTracking.Domain;
using EduTracking.Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace EduTracking.IntegrationTests;

public sealed class PrivateBookingTests : IDisposable
{
    private static readonly WallClock Cairo = new(Seed.Zone);
    private readonly WebApp web = new();
    private Guid teacher;
    private Guid sara;
    private int math;

    public PrivateBookingTests()
    {
        math = Seed.SubjectAsync(web.Data).GetAwaiter().GetResult();
        teacher = Seed.TeacherAsync(web.Data, math, "Omar Hassan", t => t.HourlyRate = 120).GetAwaiter().GetResult();
        sara = Seed.StudentAsync(web.Data, "Sara Ali").GetAwaiter().GetResult();
    }

    public void Dispose() => web.Dispose();

    /// <summary>Tomorrow at <paramref name="hour"/>:00 in the teacher's (Cairo) time.</summary>
    private static DateTime At(int hour) => Cairo.ToUtc(Seed.Tomorrow(), new TimeOnly(hour, 0));

    private Task<BookingResult> Book(int hour, Guid? student = null, string? message = null) =>
        web.Data.Service<PrivateBookingService, BookingResult>(s =>
            s.BookAsync(new BookingCommand(teacher, At(hour), math, [student ?? sara], student ?? sara, message)));

    private async Task<bool> IsFree(int hour)
    {
        var view = await web.Data.Service<PrivateBookingService, TeacherSlotsView?>(s => s.GetSlotsAsync(teacher, Cairo, Seed.Tomorrow()));
        return view!.Days.SelectMany(d => d.Slots).Any(s => s.StartUtc == At(hour));
    }

    private Task<GroupDetailViewModel?> TeacherView(int groupId) =>
        web.Data.Service<ClassGroupService, GroupDetailViewModel?>(s => s.GetDetailAsync(teacher, groupId, "T"));

    [Fact]
    public async Task Booking_holds_the_slot_and_goes_to_the_teacher()
    {
        var result = await Book(15, message: "Help with fractions");

        Assert.True(result.Succeeded, result.Error);
        Assert.Equal(120m, result.Total);
        Assert.False(await IsFree(15));

        var group = await web.Data.Db(db => db.ClassGroups.Include(g => g.Sessions).SingleAsync(g => g.Id == result.GroupId));
        Assert.True(group.IsPrivate);
        Assert.False(group.IsOpenForEnrollment);
        Assert.Equal(1, group.MaxStudents);
        Assert.Equal("Private Mathematics", group.Title);
        var session = Assert.Single(group.Sessions);
        Assert.Equal(At(15), session.StartUtc);
        Assert.Equal(120m, session.DefaultPrice);

        var request = Assert.Single((await TeacherView(result.GroupId))!.PendingRequests);
        Assert.Equal("Help with fractions", request.Message);

        var catalog = await web.Data.Service<StudentClassService, ClassCatalogViewModel?>(s => s.GetCatalogAsync(sara, new()));
        Assert.Empty(catalog!.Classes);
    }

    [Fact]
    public async Task Auto_approving_teachers_confirm_at_once()
    {
        await web.Data.Db(async db =>
        {
            (await db.Teachers.SingleAsync(t => t.UserId == teacher)).AutoApproveBookings = true;
            return await db.SaveChangesAsync();
        });

        var result = await Book(15);

        Assert.Contains("confirmed", result.Notice);
        var week = await web.Data.Service<StudentScheduleService, StudentWeekViewModel?>(s => s.GetWeekAsync(sara, Seed.Tomorrow()));
        var meeting = Assert.Single(week!.Days.SelectMany(d => d.Meetings));
        Assert.Equal("Private Mathematics", meeting.ClassName);
    }

    [Fact]
    public async Task Declining_frees_the_slot_and_keeps_the_answer()
    {
        var result = await Book(15);
        var requestId = (await TeacherView(result.GroupId))!.PendingRequests.Single().Id;

        await web.Data.Service<ClassGroupService, GroupResult>(s => s.DeclineRequestAsync(teacher, requestId, "I am away that day", teacher));

        Assert.True(await IsFree(15));
        var mine = await web.Data.Service<StudentClassService, MyClassesViewModel?>(s => s.GetMyClassesAsync(sara));
        var request = Assert.Single(mine!.Requests);
        Assert.Equal(BookingRequestStatus.Declined, request.Status);
        Assert.Equal("I am away that day", request.TeacherMessage);

        var classes = await web.Data.Service<TeacherClassesService, TeacherClassesViewModel>(s => s.GetAsync(teacher, "T"));
        Assert.Empty(classes.Current);
    }

    [Fact]
    public async Task Withdrawing_frees_the_slot_too()
    {
        var result = await Book(15);
        var requestId = (await web.Data.Service<StudentClassService, MyClassesViewModel?>(s => s.GetMyClassesAsync(sara)))!.Requests.Single().Id;

        await web.Data.Service<StudentClassService, GroupResult>(s => s.WithdrawRequestAsync(sara, requestId, sara));

        Assert.True(await IsFree(15));
    }

    [Fact]
    public async Task A_taken_slot_cannot_be_booked_again()
    {
        var ali = await Seed.StudentAsync(web.Data, "Ali Omar");
        Assert.True((await Book(15)).Succeeded);

        var second = await Book(15, ali);

        Assert.False(second.Succeeded);
        Assert.Contains("no longer free", second.Error);
    }

    [Fact]
    public async Task Bookings_must_respect_the_teachers_rules()
    {
        var science = await Seed.SubjectAsync(web.Data, "Science", "SCI");
        var wrongSubject = await web.Data.Service<PrivateBookingService, BookingResult>(s =>
            s.BookAsync(new BookingCommand(teacher, At(15), science, [sara], sara, null)));
        Assert.Equal("Pick one of the teacher's subjects.", wrongSubject.Error);

        Assert.Contains("no longer free", (await Book(7)).Error);   // outside working hours

        await web.Data.Db(async db =>
        {
            (await db.Teachers.SingleAsync(t => t.UserId == teacher)).IsAcceptingBookings = false;
            return await db.SaveChangesAsync();
        });
        Assert.Equal("This teacher is not taking bookings right now.", (await Book(15)).Error);
    }

    [Fact]
    public async Task Student_books_through_the_pages_and_only_they_can_open_the_session()
    {
        var browser = await web.SignInAsync("sara.ali");
        var start = At(15).ToString("yyyy-MM-ddTHH:mm:ssZ");
        await PageSnapshot.SaveAsync(browser, $"/Student/Book?teacher={teacher}&start={start}", "student-book");

        var booked = await browser.PostFormAsync($"/Student/Book?teacher={teacher}&start={start}", "/Student/Book", new()
        {
            ["teacher"] = teacher.ToString(), ["start"] = start, ["subjectId"] = math.ToString(), ["message"] = "Exam prep"
        });
        Assert.Equal("/Student/MyClasses", booked.Headers.Location!.ToString());
        var mine = await browser.GetStringAsync("/Student/MyClasses");
        Assert.Contains("Booked. The teacher confirms it soon", mine);
        Assert.Contains("Private Mathematics", mine);

        var groupId = await web.Data.Db(db => db.ClassGroups.Where(g => g.IsPrivate).Select(g => g.Id).SingleAsync());
        Assert.Contains("waiting for the teacher to confirm", await browser.GetStringAsync($"/Student/Class/{groupId}"));

        await Seed.StudentAsync(web.Data, "Ali Omar");
        var other = await web.SignInAsync("ali.omar");
        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync($"/Student/Class/{groupId}")).StatusCode);
    }
}
