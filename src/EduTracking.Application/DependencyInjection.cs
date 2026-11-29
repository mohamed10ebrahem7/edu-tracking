using EduTracking.Application.Common;
using EduTracking.Application.Courses;
using EduTracking.Application.Dashboard;
using EduTracking.Application.Events;
using EduTracking.Application.Students;
using EduTracking.Domain.Common;
using EduTracking.Domain.Courses.Events;
using EduTracking.Domain.Students.Events;
using Microsoft.Extensions.DependencyInjection;

namespace EduTracking.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddSingleton<IClock, SystemClock>();

        services.AddScoped<IStudentService, StudentService>();
        services.AddScoped<ICourseService, CourseService>();
        services.AddScoped<IDashboardService, DashboardService>();

        services.AddScoped<ActivityLogHandlers>();
        services.AddScoped<IDomainEventHandler<StudentRegistered>>(sp => sp.GetRequiredService<ActivityLogHandlers>());
        services.AddScoped<IDomainEventHandler<StudentEnrolled>>(sp => sp.GetRequiredService<ActivityLogHandlers>());
        services.AddScoped<IDomainEventHandler<StudentWithdrawn>>(sp => sp.GetRequiredService<ActivityLogHandlers>());
        services.AddScoped<IDomainEventHandler<EnrollmentCompleted>>(sp => sp.GetRequiredService<ActivityLogHandlers>());

        return services;
    }
}
