using EduTracking.Application.Accounts;
using EduTracking.Application.Common;
using EduTracking.Domain;
using EduTracking.Domain.Identity;
using EduTracking.Web.Infrastructure;

namespace EduTracking.UnitTests;

public class HelperTests
{
    [Theory]
    [InlineData("Mohamed Ali", "MA")]
    [InlineData("sara", "SA")]
    [InlineData("  ", "?")]
    public void Initials(string name, string expected) => Assert.Equal(expected, Ui.Initials(name));

    [Theory]
    [InlineData(GradeLevel.Kg1, "KG 1")]
    [InlineData(GradeLevel.Grade1, "Grade 1")]
    [InlineData(GradeLevel.Grade12, "Grade 12")]
    public void GradeLabel(GradeLevel grade, string expected) => Assert.Equal(expected, Ui.GradeLabel(grade));

    [Theory]
    [InlineData(new[] { AppRoles.Student, AppRoles.Admin }, "Admin")]
    [InlineData(new[] { AppRoles.Teacher }, "Teacher")]
    [InlineData(new[] { "parent" }, "Parent")]
    [InlineData(new string[0], "Home")]
    public void RolePanel_picks_the_highest_role(string[] roles, string expected) =>
        Assert.Equal(expected, RolePanel.ControllerFor(roles));

    [Fact]
    public void Temporary_password_meets_the_identity_policy()
    {
        for (var i = 0; i < 200; i++)
        {
            var password = AccountAdminService.GenerateTemporaryPassword();
            Assert.Equal(10, password.Length);
            Assert.Contains(password, char.IsUpper);
            Assert.Contains(password, char.IsLower);
            Assert.Contains(password, char.IsDigit);
            Assert.DoesNotContain(password, c => "Il1O0o".Contains(c));
        }
    }
}

public class TimeAgoTests
{
    private static readonly DateTime Now = new(2026, 12, 2, 12, 0, 0, DateTimeKind.Utc);

    [Theory]
    [InlineData(0, "just now")]
    [InlineData(5, "5 min ago")]
    [InlineData(60, "1 hour ago")]
    [InlineData(180, "3 hours ago")]
    [InlineData(60 * 24 * 2, "2 days ago")]
    [InlineData(60 * 24 * 40, "Oct 23, 2026")]
    public void Formats_relative_times(int minutesAgo, string expected) =>
        Assert.Equal(expected, EduTracking.Application.Admin.AdminActivityService.TimeAgo(Now.AddMinutes(-minutesAgo), Now));
}
