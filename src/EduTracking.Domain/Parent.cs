using EduTracking.Domain.Identity;

namespace EduTracking.Domain;

public class Parent
{
    public Guid UserId { get; set; }
    public ApplicationUser User { get; set; } = null!;

    public ICollection<ParentStudent> Children { get; set; } = [];
}
