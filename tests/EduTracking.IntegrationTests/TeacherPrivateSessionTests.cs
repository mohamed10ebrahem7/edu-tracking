using System.Net;
using EduTracking.Application.Booking;
using EduTracking.Application.Teaching;
using EduTracking.Domain;
using EduTracking.Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace EduTracking.IntegrationTests;

public sealed class TeacherPrivateSessionTests : IDisposable
{
    private static readonly WallClock Cairo = new(Seed.Zone);
    private readonly WebApp web = new();
    private readonly Guid teacher;
    private readonly Guid sara;
    private readonly Guid omar;
    private readonly Guid ali;
    private readonly Guid mona;
    private readonly int math;

    public TeacherPrivateSessionTests()
    {
        math = Seed.SubjectAsync(web.Data).GetAwaiter().GetResult();
        teacher = Seed.TeacherAsync(web.Data, math, "Hany Adel", t => t.HourlyRate = 150).GetAwaiter().GetResult();
        sara = Seed.StudentAsync(web.Data, "Sara Ali", GradeLevel.Grade7).GetAwaiter().GetResult();
        omar = Seed.StudentAsync(web.Data, "Omar Ali", GradeLevel.Grade7).GetAwaiter().GetResult();
        ali = Seed.StudentAsync(web.Data, "Ali Omar", GradeLevel.Grade7).GetAwaiter().GetResult();
        mona = Seed.ParentAsync(web.Data, "Mona Ali", sara, omar).GetAwaiter().GetResult();
    }

    public void Dispose() => web.Dispose();

    private static DateTime At(int hour) => Cairo.ToUtc(Seed.Tomorrow(), new TimeOnly(hour, 0));

    private async Task<int> ParentBooksBothAsync()
    {
        var result = await web.Data.Service<PrivateBookingService, BookingResult>(s =>
            s.BookForChildrenAsync(mona, teacher, At(15), math, [sara, omar], null));
        Assert.True(result.Succeeded, result.Error);
        return result.GroupId;
    }

    [Fact]
    public async Task Teacher_sees_the_session_marked_private_with_who_booked_it()
    {
        var groupId = await ParentBooksBothAsync();
        var browser = await web.SignInAsync("hany.adel");

        var page = await browser.GetStringAsync($"/Teacher/Group/{groupId}");
        Assert.Contains("Private session", page);
        Assert.Contains("by Mona Ali (parent)", page);
        Assert.Contains("Approve all", page);
        await PageSnapshot.SaveAsync(browser, $"/Teacher/Group/{groupId}", "teacher-private-group");

        Assert.Contains("Grade 7 - Private", await browser.GetStringAsync("/Teacher/Classes"));
        Assert.Contains("Grade 7 - Private", await browser.GetStringAsync($"/Teacher/Schedule?week={Seed.Tomorrow():yyyy-MM-dd}"));
    }

    [Fact]
    public async Task Approve_all_confirms_every_child_at_once()
    {
        var groupId = await ParentBooksBothAsync();

        var result = await web.Data.Service<ClassGroupService, GroupResult>(s => s.ApproveAllAsync(teacher, groupId, teacher));

        Assert.True(result.Succeeded, result.Error);
        Assert.Equal("All 2 requests approved.", result.Notice);
        var detail = await web.Data.Service<ClassGroupService, GroupDetailViewModel?>(s => s.GetDetailAsync(teacher, groupId, "T"));
        Assert.Equal(2, detail!.Members);
        Assert.Empty(detail.PendingRequests);
    }

    [Fact]
    public async Task Approve_all_through_the_page()
    {
        var groupId = await ParentBooksBothAsync();
        var browser = await web.SignInAsync("hany.adel");

        var posted = await browser.PostFormAsync($"/Teacher/Group/{groupId}", "/Teacher/ApproveAll", new() { ["groupId"] = groupId.ToString() });

        Assert.Equal(HttpStatusCode.Redirect, posted.StatusCode);
        Assert.Contains("All 2 requests approved.", await browser.GetStringAsync(posted.Headers.Location!.ToString()));
    }

    [Fact]
    public async Task Invited_students_are_counted_and_the_inviter_is_not_called_a_parent()
    {
        var result = await web.Data.Service<PrivateBookingService, BookingResult>(s =>
            s.BookAsync(new BookingCommand(teacher, At(15), math, [sara], sara, null) { InviteUserNames = ["ali.omar"] }));
        Assert.True(result.Succeeded, result.Error);

        var detail = await web.Data.Service<ClassGroupService, GroupDetailViewModel?>(s => s.GetDetailAsync(teacher, result.GroupId, "T"));
        Assert.True(detail!.IsPrivate);
        Assert.Equal(1, detail.InvitedCount);

        var invitation = await web.Data.Db(db => db.BookingRequests.SingleAsync(r => r.StudentId == ali));
        await web.Data.Service<PrivateBookingService, GroupResult>(s => s.AcceptInvitationAsync(ali, invitation.Id));

        var browser = await web.SignInAsync("hany.adel");
        var page = await browser.GetStringAsync($"/Teacher/Group/{result.GroupId}");
        Assert.Contains("invited by Sara Ali", page);
        Assert.DoesNotContain("(parent)", page);
    }

    [Fact]
    public async Task Teacher_changes_their_own_booking_settings()
    {
        var browser = await web.SignInAsync("hany.adel");
        var availability = await browser.GetStringAsync("/Teacher/Availability");
        Assert.Contains("Private sessions", availability);
        Assert.Contains("150", availability);
        await PageSnapshot.SaveAsync(browser, "/Teacher/Availability", "teacher-booking-settings");

        var posted = await browser.PostFormAsync("/Teacher/Availability", "/Teacher/SaveBookingSettings", new()
        {
            ["Booking.IsAcceptingBookings"] = "false",
            ["Booking.AutoApproveBookings"] = "true",
            ["Booking.MinBookingNoticeHours"] = "24"
        });
        Assert.Equal(HttpStatusCode.Redirect, posted.StatusCode);
        Assert.Contains("cannot book private sessions with you", await browser.GetStringAsync("/Teacher/Availability"));

        var saved = await web.Data.Db(db => db.Teachers.SingleAsync(t => t.UserId == teacher));
        Assert.False(saved.IsAcceptingBookings);
        Assert.True(saved.AutoApproveBookings);
        Assert.Equal(24, saved.MinBookingNoticeHours);
        Assert.Equal(150m, saved.HourlyRate);

        var slots = await web.Data.Service<PrivateBookingService, TeacherSlotsView?>(s => s.GetSlotsAsync(teacher, Cairo, null));
        Assert.Null(slots);   // students no longer see this teacher's free times
    }

    [Fact]
    public async Task Notice_outside_the_allowed_range_is_refused()
    {
        var before = (await web.Data.Db(db => db.Teachers.SingleAsync(t => t.UserId == teacher))).MinBookingNoticeHours;
        var result = await web.Data.Service<TeacherAvailabilityService, GroupResult>(s =>
            s.SaveBookingSettingsAsync(teacher, new BookingSettingsInput { MinBookingNoticeHours = 500 }));

        Assert.False(result.Succeeded);
        Assert.Equal(before, (await web.Data.Db(db => db.Teachers.SingleAsync(t => t.UserId == teacher))).MinBookingNoticeHours);
    }
}
