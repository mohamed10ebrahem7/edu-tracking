using EduTracking.Domain.Identity;

namespace EduTracking.Application.Admin;

/// <summary>The activity log and the roles overview.</summary>
public sealed class AdminSettingsSupport
{
    /// <summary>What each role is for. Roles are fixed in code (<see cref="AppRoles"/>), not configurable.</summary>
    internal static readonly Dictionary<string, (string Tone, string ListAction, string[] CanDo)> RoleInfo = new()
    {
        [AppRoles.Admin] = ("blue", "Admins", [
            N("Create, edit, deactivate and reset the password of every account"),
            N("Link parents to children"),
            N("See every class, meeting, exam and report (read-only)")]),
        [AppRoles.Teacher] = ("green", "Teachers", [
            N("Set working hours and time off, create and run classes"),
            N("Approve or decline join requests, remove students"),
            N("Take attendance, rate students, write session reports"),
            N("Set exams, mark them and release results")]),
        [AppRoles.Student] = ("purple", "Students", [
            N("Find classes for their grade and ask to join"),
            N("See their schedule, past sessions, feedback and released marks")]),
        [AppRoles.Parent] = ("orange", "Parents", [
            N("Follow each linked child's schedule, classes and released marks"),
            N("Ask to join classes for a child, withdraw requests, leave classes"),
            N("Teacher feedback marked as not for parents stays hidden")])
    };
}
