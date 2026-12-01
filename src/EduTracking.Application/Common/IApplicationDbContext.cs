using EduTracking.Domain;
using EduTracking.Domain.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace EduTracking.Application.Common;

/// <summary>
/// The persistence port the use cases depend on. Implemented by
/// <c>ApplicationDbContext</c> in Infrastructure, so the Application layer never
/// references a database provider or the concrete context.
/// </summary>
public interface IApplicationDbContext
{
    DbSet<ApplicationUser> Users { get; }
    DbSet<ApplicationRole> Roles { get; }
    DbSet<IdentityUserRole<Guid>> UserRoles { get; }

    DbSet<Student> Students { get; }
    DbSet<Teacher> Teachers { get; }
    DbSet<Parent> Parents { get; }
    DbSet<ParentStudent> ParentStudents { get; }

    DbSet<Subject> Subjects { get; }
    DbSet<TeacherSubject> TeacherSubjects { get; }

    DbSet<TeacherWeeklyAvailability> TeacherAvailabilities { get; }
    DbSet<TeacherTimeOff> TeacherTimeOffs { get; }
    DbSet<TeacherSlot> TeacherSlots { get; }

    DbSet<ClassGroup> ClassGroups { get; }
    DbSet<ClassGroupSchedule> ClassGroupSchedules { get; }
    DbSet<ClassGroupMember> ClassGroupMembers { get; }

    DbSet<Session> Sessions { get; }
    DbSet<SessionParticipant> SessionParticipants { get; }
    DbSet<SessionReport> SessionReports { get; }
    DbSet<BookingRequest> BookingRequests { get; }

    DbSet<Exam> Exams { get; }
    DbSet<ExamAttempt> ExamAttempts { get; }

    /// <summary>Transactions and execution strategies for multi-step use cases.</summary>
    DatabaseFacade Database { get; }

    EntityEntry<TEntity> Entry<TEntity>(TEntity entity) where TEntity : class;

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
