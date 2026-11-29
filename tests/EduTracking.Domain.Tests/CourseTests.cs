using EduTracking.Domain.Common;
using EduTracking.Domain.Courses;
using EduTracking.Domain.Courses.Events;
using EduTracking.Domain.Students;
using EduTracking.Domain.Students.Events;

namespace EduTracking.Domain.Tests;

public class CourseTests
{
    private static readonly DateTime Now = new(2026, 9, 1, 8, 0, 0, DateTimeKind.Utc);

    private static Student NewStudent(string first = "Ada") =>
        Student.Register(PersonName.Create(first, "Lovelace"), Email.Create($"{first}@example.com"), Now);

    private static Course NewCourse(int capacity = 2) =>
        Course.Create(CourseCode.Create("CS-101"), "Intro to CS", null, capacity);

    [Fact]
    public void Registering_a_student_raises_an_event()
    {
        var student = NewStudent();
        Assert.True(student.IsActive);
        Assert.IsType<StudentRegistered>(Assert.Single(student.DomainEvents));
    }

    [Fact]
    public void Enroll_adds_an_active_enrollment_and_raises_an_event()
    {
        var course = NewCourse();
        var student = NewStudent();

        var enrollment = course.Enroll(student, Now);

        Assert.True(enrollment.IsActive);
        Assert.Equal(1, course.ActiveEnrollmentCount);
        Assert.Equal(1, course.AvailableSeats);
        var e = Assert.IsType<StudentEnrolled>(Assert.Single(course.DomainEvents));
        Assert.Equal(student.Id, e.StudentId);
    }

    [Fact]
    public void Cannot_enroll_the_same_student_twice()
    {
        var course = NewCourse();
        var student = NewStudent();
        course.Enroll(student, Now);

        Assert.Throws<DomainException>(() => course.Enroll(student, Now));
    }

    [Fact]
    public void Can_re_enroll_after_withdrawing()
    {
        var course = NewCourse();
        var student = NewStudent();
        course.Enroll(student, Now);
        course.Withdraw(student.Id, Now);

        course.Enroll(student, Now);

        Assert.Equal(2, course.Enrollments.Count);
        Assert.Equal(1, course.ActiveEnrollmentCount);
    }

    [Fact]
    public void Cannot_exceed_capacity()
    {
        var course = NewCourse(capacity: 1);
        course.Enroll(NewStudent("Ada"), Now);

        var ex = Assert.Throws<DomainException>(() => course.Enroll(NewStudent("Grace"), Now));
        Assert.Contains("full", ex.Message);
    }

    [Fact]
    public void Inactive_students_cannot_enroll()
    {
        var student = NewStudent();
        student.Deactivate();

        Assert.Throws<DomainException>(() => NewCourse().Enroll(student, Now));
    }

    [Fact]
    public void Progress_must_move_forward_within_bounds()
    {
        var course = NewCourse();
        var student = NewStudent();
        course.Enroll(student, Now);

        course.RecordProgress(student.Id, 40);
        Assert.Throws<DomainException>(() => course.RecordProgress(student.Id, 30));
        Assert.Throws<DomainException>(() => course.RecordProgress(student.Id, 101));
        Assert.Equal(40, course.Enrollments.Single().ProgressPercent);
    }

    [Fact]
    public void Completing_sets_grade_and_closes_the_enrollment()
    {
        var course = NewCourse();
        var student = NewStudent();
        course.Enroll(student, Now);

        course.CompleteEnrollment(student.Id, Grade.Create(88), Now);

        var enrollment = course.Enrollments.Single();
        Assert.Equal(EnrollmentStatus.Completed, enrollment.Status);
        Assert.Equal(100, enrollment.ProgressPercent);
        Assert.Equal("B", enrollment.FinalGrade!.Letter);
        Assert.Equal(0, course.ActiveEnrollmentCount);
        Assert.Contains(course.DomainEvents, e => e is EnrollmentCompleted);
        Assert.Throws<DomainException>(() => course.RecordProgress(student.Id, 100));
    }

    [Fact]
    public void Capacity_cannot_drop_below_active_enrollments()
    {
        var course = NewCourse(capacity: 2);
        course.Enroll(NewStudent("Ada"), Now);
        course.Enroll(NewStudent("Grace"), Now);

        Assert.Throws<DomainException>(() => course.UpdateDetails("Intro", null, 1));
    }

    [Fact]
    public void Archiving_requires_no_active_enrollments_and_blocks_new_ones()
    {
        var course = NewCourse();
        var student = NewStudent();
        course.Enroll(student, Now);
        Assert.Throws<DomainException>(course.Archive);

        course.Withdraw(student.Id, Now);
        course.Archive();

        Assert.True(course.IsArchived);
        Assert.Throws<DomainException>(() => course.Enroll(NewStudent("Grace"), Now));
    }
}
