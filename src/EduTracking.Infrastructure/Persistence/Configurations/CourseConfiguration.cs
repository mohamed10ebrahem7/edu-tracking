using EduTracking.Domain.Courses;
using EduTracking.Domain.Students;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EduTracking.Infrastructure.Persistence.Configurations;

internal sealed class CourseConfiguration : IEntityTypeConfiguration<Course>
{
    public void Configure(EntityTypeBuilder<Course> builder)
    {
        builder.ToTable("Courses");
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id)
            .HasConversion(id => id.Value, value => new CourseId(value))
            .ValueGeneratedNever();

        builder.Property(c => c.Code)
            .HasConversion(code => code.Value, value => CourseCode.Create(value))
            .HasMaxLength(CourseCode.MaxLength)
            .IsRequired();
        builder.HasIndex(c => c.Code).IsUnique();

        builder.Property(c => c.Title).HasMaxLength(Course.TitleMaxLength).IsRequired();
        builder.Property(c => c.Description).HasMaxLength(Course.DescriptionMaxLength);
        builder.Property(c => c.Capacity).IsRequired();
        builder.Property(c => c.IsArchived).IsRequired();

        // Enrollments belong to the Course aggregate and are only reachable through it.
        builder.HasMany(c => c.Enrollments)
            .WithOne()
            .HasForeignKey(e => e.CourseId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(c => c.Enrollments)
            .HasField("_enrollments")
            .UsePropertyAccessMode(PropertyAccessMode.Field)
            .AutoInclude();

        builder.Ignore(c => c.DomainEvents);
    }
}

internal sealed class EnrollmentConfiguration : IEntityTypeConfiguration<Enrollment>
{
    public void Configure(EntityTypeBuilder<Enrollment> builder)
    {
        builder.ToTable("Enrollments");
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id)
            .HasConversion(id => id.Value, value => new EnrollmentId(value))
            .ValueGeneratedNever();
        builder.Property(e => e.CourseId)
            .HasConversion(id => id.Value, value => new CourseId(value));
        builder.Property(e => e.StudentId)
            .HasConversion(id => id.Value, value => new StudentId(value));

        // Another aggregate is referenced by identity only; the FK keeps the data consistent.
        builder.HasOne<Student>()
            .WithMany()
            .HasForeignKey(e => e.StudentId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(e => new { e.CourseId, e.StudentId });

        builder.Property(e => e.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(e => e.ProgressPercent).IsRequired();
        builder.Property(e => e.FinalGrade)
            .HasConversion(grade => grade!.Score, score => Grade.Create(score))
            .HasColumnName("FinalScore")
            .HasPrecision(5, 2);
    }
}
