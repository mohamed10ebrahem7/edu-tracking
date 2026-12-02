using System.Net;
using System.Text.RegularExpressions;
using EduTracking.Application.Booking;
using EduTracking.Application.Parents;
using EduTracking.Application.Teaching;
using EduTracking.Domain;
using EduTracking.Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace EduTracking.IntegrationTests;

public sealed class ParentBookingTests : IDisposable
{
    private static readonly WallClock Cairo = new(Seed.Zone);
    private readonly WebApp web = new();
    private readonly Guid teacher;
    private readonly Guid sara;
    private readonly Guid omar;
    private readonly Guid stranger;
    private readonly Guid mona;
    private readonly int math;

    public ParentBookingTests()
    {
        math = Seed.SubjectAsync(web.Data).GetAwaiter().GetResult();
        teacher = Seed.TeacherAsync(web.Data, math, "Hany Adel", t => t.HourlyRate = 150).GetAwaiter().GetResult();
        sara = Seed.StudentAsync(web.Data, "Sara Ali", GradeLevel.Grade7).GetAwaiter().GetResult();
        omar = Seed.StudentAsync(web.Data, "Omar Ali", GradeLevel.Grade9).GetAwaiter().GetResult();
        stranger = Seed.StudentAsync(web.Data, "Laila Samir").GetAwaiter().GetResult();
        mona = Seed.ParentAsync(web.Data, "Mona Ali", sara, omar).GetAwaiter().GetResult();
    }

    public void Dispose() => web.Dispose();

    private static DateTime At(int hour) => Cairo.ToUtc(Seed.Tomorrow(), new TimeOnly(hour, 0));

    private Task<BookingResult> Book(params Guid[] children) =>
        web.Data.Service<PrivateBookingService, BookingResult>(s =>
            s.BookForChildrenAsync(mona, teacher, At(15), math, children, "Both need algebra"));

    [Fact]
    public async Task Parent_books_one_session_for_two_children_and_pays_per_child()
    {
        var result = await Book(sara, omar);

        Assert.True(result.Succeeded, result.Error);
        Assert.Equal(300m, result.Total);   // 150 per child for one hour, two children
        Assert.Contains("on each child's Classes page", result.Notice);

        var group = await web.Data.Db(db => db.ClassGroups.SingleAsync(g => g.Id == result.GroupId));
        Assert.True(group.IsPrivate);
        Assert.Equal(2, group.MaxStudents);

        var requests = await web.Data.Db(db => db.BookingRequests.Where(r => r.ClassGroupId == result.GroupId).ToListAsync());
        Assert.Equal(2, requests.Count);
        Assert.All(requests, r =>
        {
            Assert.Equal(BookingRequestStatus.Pending, r.Status);   // no acceptance step for children
            Assert.Equal(mona, r.RequestedByUserId);
        });
    }

    [Fact]
    public async Task Auto_approving_teacher_confirms_every_child()
    {
        await web.Data.Db(async db =>
        {
            (await db.Teachers.SingleAsync(t => t.UserId == teacher)).AutoApproveBookings = true;
            return await db.SaveChangesAsync();
        });

        var result = await Book(sara, omar);

        Assert.True(result.Succeeded, result.Error);
        var detail = await web.Data.Service<ClassGroupService, GroupDetailViewModel?>(s => s.GetDetailAsync(teacher, result.GroupId, "T"));
        Assert.Equal(2, detail!.Members);
    }

    [Fact]
    public async Task Parent_cannot_book_for_someone_elses_child_or_for_nobody()
    {
        Assert.Equal("You can only book for your own children.", (await Book(sara, stranger)).Error);
        Assert.Equal("Choose at least one child.", (await Book()).Error);
        Assert.False(await web.Data.Db(db => db.ClassGroups.AnyAsync(g => g.IsPrivate)));
    }

    [Fact]
    public async Task Parent_books_through_the_pages()
    {
        var browser = await web.SignInAsync("mona.ali");

        var teachers = await browser.GetStringAsync("/Parent/Teachers");
        Assert.Contains("Hany Adel", teachers);
        Assert.Contains("Book a Teacher", teachers);
        await PageSnapshot.SaveAsync(browser, "/Parent/Teachers", "parent-teachers");

        var slots = await browser.GetStringAsync($"/Parent/Teacher/{teacher}?child={omar}");
        Assert.Contains("per child per hour", slots);
        Assert.Contains("/Parent/Book?", slots);

        var start = At(15).ToString("yyyy-MM-ddTHH:mm:ssZ");
        var formPage = $"/Parent/Book?teacher={teacher}&start={start}&child={omar}";
        var form = await browser.GetStringAsync(formPage);
        Assert.Contains("Who is it for?", form);
        await PageSnapshot.SaveAsync(browser, formPage, "parent-book");

        var token = WebUtility.HtmlDecode(Regex.Match(form, "name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"").Groups[1].Value);
        var posted = await browser.PostAsync("/Parent/Book", new FormUrlEncodedContent(
        [
            new("__RequestVerificationToken", token),
            new("teacher", teacher.ToString()),
            new("start", start),
            new("subjectId", math.ToString()),
            new("children", sara.ToString()),
            new("children", omar.ToString())
        ]));

        Assert.Equal(HttpStatusCode.Redirect, posted.StatusCode);
        var classes = await browser.GetStringAsync(posted.Headers.Location!.ToString());
        Assert.Contains("Booked. The teacher confirms it soon", classes);
        Assert.Contains("Private Mathematics", classes);
        Assert.Contains("Private Mathematics", await browser.GetStringAsync($"/Parent/Classes?child={sara}"));
    }

    [Fact]
    public async Task Students_do_not_reach_the_parent_booking_pages()
    {
        var browser = await web.SignInAsync("sara.ali");
        var response = await browser.GetAsync("/Parent/Teachers");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Contains("/Account/AccessDenied", response.Headers.Location!.ToString());
    }
}
