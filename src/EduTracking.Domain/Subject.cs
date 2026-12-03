namespace EduTracking.Domain;

public class Subject : IAuditable
{
    public int Id { get; set; }
    public string Name { get; set; } = null!;
    /// <summary>The Arabic name, shown on Arabic pages; <see cref="Name"/> (English) is used when empty.</summary>
    public string? NameAr { get; set; }

    public string Code { get; set; } = null!;
    public string? Description { get; set; }
    public bool IsActive { get; set; } = true;

    public DateTime CreatedAtUtc { get; set; }
    public DateTime? UpdatedAtUtc { get; set; }

    public ICollection<TeacherSubject> Teachers { get; set; } = [];
    public ICollection<ClassGroup> ClassGroups { get; set; } = [];
    public ICollection<Session> Sessions { get; set; } = [];
    public ICollection<Exam> Exams { get; set; } = [];
}
