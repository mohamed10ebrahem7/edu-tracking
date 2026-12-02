using EduTracking.Application.Booking;
using EduTracking.Domain;
using EduTracking.Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace EduTracking.IntegrationTests;

public sealed class BookingSlotsTests : IDisposable
{
    private readonly WebApp web = new();
    private Guid teacher;
    private int math;

    public BookingSlotsTests()
    {
        math = Seed.SubjectAsync(web.Data).GetAwaiter().GetResult();
        teacher = Seed.TeacherAsync(web.Data, math, "Omar Hassan").GetAwaiter().GetResult();   // 08:00-20:00 daily, rate 100
    }

    public void Dispose() => web.Dispose();

    private static readonly WallClock Cairo = new(Seed.Zone);

    private Task<TeacherSlotsView?> Slots(WallClock? viewer = null, DateOnly? week = null) =>
        web.Data.Service<PrivateBookingService, TeacherSlotsView?>(s => s.GetSlotsAsync(teacher, viewer ?? Cairo, week ?? Seed.Tomorrow()));

    private static IEnumerable<FreeSlot> On(TeacherSlotsView view, DateOnly date) => view.Days.Single(d => d.Date == date).Slots;

    private Task<int> Teacher(Action<Teacher> change) =>
        web.Data.Db(async db =>
        {
            change(await db.Teachers.SingleAsync(t => t.UserId == teacher));
            return await db.SaveChangesAsync();
        });

    [Fact]
    public async Task Free_hours_are_offered_at_the_rate_per_student()
    {
        var day = Seed.Tomorrow();
        var slots = On((await Slots())!, day).ToList();

        Assert.Equal(12, slots.Count);                         // 08:00 to 20:00 in one-hour slots
        Assert.Equal(new TimeOnly(8, 0), slots[0].Start);
        Assert.All(slots, s => Assert.Equal(100m, s.PricePerStudent));
    }

    [Fact]
    public async Task Classes_and_time_off_are_not_free()
    {
        var day = Seed.Tomorrow();
        await Seed.ClassAsync(web.Data, teacher, math, day, day.DayOfWeek, hour: 16);
        await web.Data.Db(db =>
        {
            db.TeacherTimeOffs.Add(new TeacherTimeOff
            {
                TeacherId = teacher, StartUtc = Cairo.ToUtc(day, new TimeOnly(9, 0)), EndUtc = Cairo.ToUtc(day, new TimeOnly(11, 0))
            });
            return db.SaveChangesAsync();
        });

        var starts = On((await Slots())!, day).Select(s => s.Start.Hour).ToList();

        Assert.DoesNotContain(16, starts);
        Assert.DoesNotContain(9, starts);
        Assert.DoesNotContain(10, starts);
        Assert.Contains(8, starts);
        Assert.Contains(11, starts);
    }

    [Fact]
    public async Task The_teachers_notice_period_and_booking_switch_are_respected()
    {
        await Teacher(t => t.MinBookingNoticeHours = 24 * 3);
        Assert.Empty(On((await Slots())!, Seed.Tomorrow()));

        await Teacher(t => t.IsAcceptingBookings = false);
        Assert.Null(await Slots());
        var listed = await web.Data.Service<PrivateBookingService, IReadOnlyList<BookableTeacher>>(s => s.ListTeachersAsync(Cairo, null));
        Assert.Empty(listed);
    }

    [Fact]
    public async Task Times_are_shown_in_the_viewers_zone()
    {
        var london = new WallClock("Europe/London");
        var day = Seed.Tomorrow();

        var cairoFirst = On((await Slots())!, day).First();
        var londonView = await Slots(london, day);
        var same = londonView!.Days.SelectMany(d => d.Slots).Single(s => s.StartUtc == cairoFirst.StartUtc);

        Assert.Equal(london.ToLocal(cairoFirst.StartUtc).Time, same.Start);
        Assert.NotEqual(cairoFirst.Start, same.Start);
    }

    [Fact]
    public async Task Pages_list_teachers_with_their_rate_and_free_times()
    {
        await Teacher(t => { t.HourlyRate = 150; t.Bio = "Maths teacher for ten years."; });
        await Seed.StudentAsync(web.Data, "Sara Ali");
        var browser = await web.SignInAsync("sara.ali");

        var list = await browser.GetStringAsync("/Student/Teachers");
        Assert.Contains("Omar Hassan", list);
        Assert.Contains("150", list);
        Assert.Contains("per student / hour", list);
        await PageSnapshot.SaveAsync(browser, "/Student/Teachers", "student-teachers");

        var page = await browser.GetStringAsync($"/Student/Teacher/{teacher}?week={Seed.Tomorrow():yyyy-MM-dd}");
        Assert.Contains("08:00 - 09:00", page);
        await PageSnapshot.SaveAsync(browser, $"/Student/Teacher/{teacher}?week={Seed.Tomorrow():yyyy-MM-dd}", "student-teacher-slots");
    }
}
