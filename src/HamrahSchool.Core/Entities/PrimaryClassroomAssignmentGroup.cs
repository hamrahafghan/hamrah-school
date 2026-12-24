namespace HamrahSchool.Core.Entities;

public sealed class PrimaryClassroomAssignmentGroup
{
    private PrimaryClassroomAssignmentGroup() { }

    public Guid Id { get; private set; }
    public Guid AcademicYearId { get; private set; }
    public Guid ClassSectionId { get; private set; }
    public Guid TeacherId { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public bool IsActive { get; private set; }

    public PrimaryClassroomAssignmentGroup(
        Guid academicYearId, Guid classSectionId, Guid teacherId)
    {
        if (academicYearId == Guid.Empty || classSectionId == Guid.Empty || teacherId == Guid.Empty)
            throw new ArgumentException("سال، بخش و استاد گروه ابتدایی الزامی است.");
        Id = Guid.NewGuid();
        AcademicYearId = academicYearId;
        ClassSectionId = classSectionId;
        TeacherId = teacherId;
        CreatedAtUtc = DateTime.UtcNow;
        // The service creates the group as inactive, inserts all subject rows,
        // then activates it in the same transaction. SQLite triggers enforce
        // that activation only succeeds when an active assignment exists.
        IsActive = false;
    }

    public void Activate() => IsActive = true;

    public void Deactivate() => IsActive = false;
}
