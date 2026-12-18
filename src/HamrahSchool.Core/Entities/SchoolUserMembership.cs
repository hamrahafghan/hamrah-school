namespace HamrahSchool.Core.Entities;

public class SchoolUserMembership
{
    public Guid Id { get; set; }

    public Guid UserId { get; set; }

    public Guid SchoolId { get; set; }

    public Guid? TeacherId { get; set; }

    public bool IsActive { get; set; } = true;

    public DateTime CreatedAt { get; set; }

    public DateTime? DeactivatedAt { get; set; }
}
