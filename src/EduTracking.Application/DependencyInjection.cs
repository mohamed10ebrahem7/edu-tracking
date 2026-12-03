using EduTracking.Application.Admin;
using EduTracking.Application.Booking;
using EduTracking.Application.Parents;
using EduTracking.Application.Students;
using EduTracking.Application.Teaching;
using EduTracking.Application.Common.Messaging;
using MediatR;
using Microsoft.Extensions.DependencyInjection;

namespace EduTracking.Application;

public static class DependencyInjection
{
    /// <summary>Registers the use-case services the controllers call.</summary>
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddMediatR(config =>
        {
            config.RegisterServicesFromAssembly(typeof(DependencyInjection).Assembly);
            config.AddOpenBehavior(typeof(LoggingBehavior<,>));
        });

        services.AddScoped<AccountAdminService>();
        services.AddScoped<AccountSelfService>();
        services.AddScoped<RegistrationService>();
        services.AddScoped<TeacherAdminService>();
        services.AddScoped<AdminSubjectService>();
        services.AddScoped<StudentAdminService>();
        services.AddScoped<ParentAdminService>();
        services.AddScoped<AdminUserService>();
        services.AddScoped<AdminActivityService>();
        services.AddScoped<AdminDashboardService>();
        services.AddScoped<AdminClassService>();
        services.AddScoped<AdminSessionsService>();
        services.AddScoped<AdminExamService>();
        services.AddScoped<AdminReportService>();
        services.AddScoped<AdminSettingsService>();
        services.AddScoped<AdminApprovalService>();

        services.AddScoped<ClassGroupService>();
        services.AddScoped<TeacherScheduleService>();
        services.AddScoped<TeacherAvailabilityService>();
        services.AddScoped<TeacherMeetingService>();
        services.AddScoped<TeacherClassesService>();
        services.AddScoped<TeacherExamService>();
        services.AddScoped<TeacherStudentsService>();

        services.AddScoped<PrivateBookingService>();

        services.AddScoped<StudentPortalService>();
        services.AddScoped<StudentClassService>();
        services.AddScoped<StudentScheduleService>();
        services.AddScoped<StudentReportService>();
        services.AddScoped<StudentDashboardService>();

        services.AddScoped<ParentPortalService>();
        services.AddScoped<ParentLinkService>();

        return services;
    }
}
