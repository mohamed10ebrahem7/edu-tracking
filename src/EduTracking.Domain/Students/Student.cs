using EduTracking.Domain.Common;
using EduTracking.Domain.Students.Events;

namespace EduTracking.Domain.Students;

/// <summary>Aggregate root: a learner whose educational activity is tracked.</summary>
public sealed class Student : AggregateRoot<StudentId>
{
    public PersonName Name { get; private set; } = null!;
    public Email Email { get; private set; } = null!;
    public DateTime RegisteredOnUtc { get; private set; }
    public bool IsActive { get; private set; }

    private Student() { } // EF Core

    private Student(StudentId id, PersonName name, Email email, DateTime registeredOnUtc) : base(id)
    {
        Name = name;
        Email = email;
        RegisteredOnUtc = registeredOnUtc;
        IsActive = true;
    }

    public static Student Register(PersonName name, Email email, DateTime nowUtc)
    {
        var student = new Student(StudentId.New(), name, email, nowUtc);
        student.Raise(new StudentRegistered(student.Id, email.Value, nowUtc));
        return student;
    }

    public void UpdateDetails(PersonName name, Email email)
    {
        Name = name;
        Email = email;
    }

    public void Deactivate()
    {
        if (!IsActive)
            throw new DomainException("Student is already inactive.");
        IsActive = false;
    }

    public void Reactivate()
    {
        if (IsActive)
            throw new DomainException("Student is already active.");
        IsActive = true;
    }
}
