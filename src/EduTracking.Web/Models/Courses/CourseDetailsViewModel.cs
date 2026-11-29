using EduTracking.Application.Courses;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace EduTracking.Web.Models.Courses;

public sealed record CourseDetailsViewModel(CourseDetailsDto Course, IReadOnlyList<SelectListItem> EnrollableStudents);
