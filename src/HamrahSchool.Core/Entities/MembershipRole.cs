namespace HamrahSchool.Core.Entities;

public class MembershipRole
{
    public Guid Id { get; set; }

    public Guid MembershipId { get; set; }

    public Guid RoleId { get; set; }

    public DateTime AssignedAtUtc { get; set; }

    public Guid? AssignedByUserId { get; set; }

    public DateTime? RevokedAtUtc { get; set; }

    public Guid? RevokedByUserId { get; set; }

    public bool IsActive { get; set; } = true;
}
