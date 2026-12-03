using EduTracking.Application.Admin;
using EduTracking.Application.Booking;
using EduTracking.Application.Parents;
using EduTracking.Application.Students;
using EduTracking.Application.Teaching;
using EduTracking.Application.Common.Messaging;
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

        // Shared helpers the handlers use; the use cases themselves are MediatR handlers.
        services.AddScoped<AccountManager>();
        services.AddScoped<AdminActivityFeed>();
        services.AddScoped<AdminApprovalSupport>();
        services.AddScoped<AdminDashboardSupport>();
        services.AddScoped<AdminExamSupport>();
        services.AddScoped<AdminLookups>();
        services.AddScoped<AdminSessionsSupport>();
        services.AddScoped<AdminSettingsSupport>();
        services.AddScoped<AdminSubjectSupport>();
        services.AddScoped<AdminUserSupport>();
        services.AddScoped<BookingSupport>();
        services.AddScoped<ClassGroupSupport>();
        services.AddScoped<ParentAdminSupport>();
        services.AddScoped<ParentLinkSupport>();
        services.AddScoped<ParentPortalSupport>();
        services.AddScoped<RegistrationSupport>();
        services.AddScoped<StudentAdminSupport>();
        services.AddScoped<StudentClassSupport>();
        services.AddScoped<StudentReportSupport>();
        services.AddScoped<StudentScheduleSupport>();
        services.AddScoped<TeacherAdminSupport>();
        services.AddScoped<TeacherAvailabilitySupport>();
        services.AddScoped<TeacherClassesSupport>();
        services.AddScoped<TeacherExamSupport>();
        services.AddScoped<TeacherMeetingSupport>();
        services.AddScoped<TeacherScheduleSupport>();
        services.AddScoped<TeacherStudentsSupport>();

        return services;
    }
}
