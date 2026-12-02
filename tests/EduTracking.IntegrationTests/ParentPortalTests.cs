using EduTracking.Application.Parents;
using EduTracking.Application.Students;
using EduTracking.Application.Teaching;
using EduTracking.Domain;
using Microsoft.EntityFrameworkCore;

namespace EduTracking.IntegrationTests;

public sealed class ParentPortalTests : IAsyncLifetime
{
    private readonly TestApp app = new();
    private Guid sara;
    private Guid omar;
    private Guid parent;

    public async Task InitializeAsync()
    {
        sara = await Seed.StudentAsync(app, "Sara Ali", GradeLevel.Grade7);
        omar = await Seed.StudentAsync(app, "Omar Ali", GradeLevel.Grade9);
        parent = await Seed.ParentAsync(app, "Mona Ali", sara, omar);
    }

    public async Task DisposeAsync() => await app.DisposeAsync();

    private Task<ParentHeader?> Header(Guid? who = null) =>
        app.Service<ParentPortalService, ParentHeader?>(s => s.GetHeaderAsync(who ?? parent));

    [Fact]
    public async Task Parent_sees_only_their_linked_active_children()
    {
        await Seed.StudentAsync(app, "Someone Else");
        var header = await Header();

        Assert.Equal(["Omar Ali", "Sara Ali"], header!.Children.Select(c => c.FullName));
        Assert.Equal("Parent of Omar and Sara", header.Subtitle);

        await app.Db(async db =>
        {
            (await db.Users.SingleAsync(u => u.Id == omar)).IsActive = false;
            return await db.SaveChangesAsync();
        });
        Assert.Equal("Sara Ali", Assert.Single((await Header())!.Children).FullName);
    }

    [Fact]
    public async Task Resolving_a_child_only_works_for_linked_children()
    {
        var stranger = await Seed.StudentAsync(app, "Not Mine");
        var header = await Header();

        Assert.Equal(sara, header!.Resolve(sara)!.StudentId);
        Assert.Null(header.Resolve(stranger));
        Assert.Equal(omar, header.Resolve(null)!.StudentId);   // first child, alphabetically
    }

    [Fact]
    public async Task Non_parent_accounts_get_no_portal()
    {
        Assert.Null(await Header(sara));
    }

    [Fact]
    public async Task Home_shows_each_childs_classes_requests_and_next_class()
    {
        var math = await Seed.SubjectAsync(app);
        var teacher = await Seed.TeacherAsync(app, math);
        var algebra = await Seed.ClassAsync(app, teacher, math, Seed.Tomorrow(), Seed.Tomorrow().DayOfWeek, title: "Algebra");
        var review = await Seed.ClassAsync(app, teacher, math, Seed.Tomorrow(), Seed.Tomorrow().DayOfWeek, title: "Review", hour: 10);
        await Classroom.JoinAsync(app, sara, algebra);
        await app.Service<StudentClassService, GroupResult>(s => s.RequestToJoinAsync(sara, review, null, sara));

        var home = await app.Service<ParentPortalService, ParentHomeViewModel?>(s => s.GetHomeAsync(parent));

        var card = home!.Cards.Single(c => c.Child.StudentId == sara);
        Assert.Equal(1, card.CurrentClasses);
        Assert.Equal(1, card.PendingRequests);
        Assert.Equal("Algebra", card.NextMeeting!.ClassName);
        Assert.Null(home.Cards.Single(c => c.Child.StudentId == omar).NextMeeting);
    }
}
