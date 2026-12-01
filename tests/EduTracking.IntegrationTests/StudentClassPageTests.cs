using System.Net;
using EduTracking.Domain;

namespace EduTracking.IntegrationTests;

public sealed class StudentClassPageTests : IDisposable
{
    private readonly WebApp web = new();

    public void Dispose() => web.Dispose();

    [Fact]
    public async Task Student_finds_a_class_and_asks_to_join_and_the_teacher_sees_it()
    {
        var math = await Seed.SubjectAsync(web.Data);
        var teacher = await Seed.TeacherAsync(web.Data, math, "Omar Hassan");
        var groupId = await Seed.ClassAsync(web.Data, teacher, math, Seed.Tomorrow(), Seed.Tomorrow().DayOfWeek, title: "Algebra basics");
        await Seed.StudentAsync(web.Data, "Sara Ali", GradeLevel.Grade7);
        var student = await web.SignInAsync("sara.ali");

        var catalog = await student.GetStringAsync("/Student/Classes");
        Assert.Contains("Algebra basics", catalog);
        Assert.Contains("Open to join", catalog);
        await PageSnapshot.SaveAsync(student, "/Student/Classes", "student-classes");

        var request = await student.PostFormAsync($"/Student/Class/{groupId}", $"/Student/RequestToJoin/{groupId}",
            new() { ["message"] = "Hello teacher" });
        Assert.Equal(HttpStatusCode.Redirect, request.StatusCode);

        var detail = await student.GetStringAsync($"/Student/Class/{groupId}");
        Assert.Contains("Request sent", detail);
        await PageSnapshot.SaveAsync(student, $"/Student/Class/{groupId}", "student-class");

        var teacherBrowser = await web.SignInAsync("omar.hassan");
        var teacherPage = await teacherBrowser.GetStringAsync($"/Teacher/Group/{groupId}");
        Assert.Contains("Waiting to join (1)", teacherPage);
        Assert.Contains("Sara Ali", teacherPage);
        Assert.Contains("Hello teacher", teacherPage);
    }

    [Fact]
    public async Task Class_from_another_grade_is_not_found()
    {
        var math = await Seed.SubjectAsync(web.Data);
        var teacher = await Seed.TeacherAsync(web.Data, math);
        var groupId = await Seed.ClassAsync(web.Data, teacher, math, Seed.Tomorrow(), Seed.Tomorrow().DayOfWeek, GradeLevel.Grade11);
        await Seed.StudentAsync(web.Data, "Sara Ali", GradeLevel.Grade7);
        var student = await web.SignInAsync("sara.ali");

        Assert.Equal(HttpStatusCode.NotFound, (await student.GetAsync($"/Student/Class/{groupId}")).StatusCode);
    }
}
