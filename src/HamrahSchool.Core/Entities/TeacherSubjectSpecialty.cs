namespace HamrahSchool.Core.Entities;

public class TeacherSubjectSpecialty
{
    public Guid Id { get; private set; }

    public Guid TeacherId { get; private set; }

    public Guid SubjectId { get; private set; }

    public DateTime CreatedAtUtc { get; private set; }

    public bool IsActive { get; private set; }

    private TeacherSubjectSpecialty()
    {
    }

    public TeacherSubjectSpecialty(
        Guid teacherId,
        Guid subjectId)
    {
        if (teacherId == Guid.Empty)
            throw new ArgumentException("استاد معتبر نیست.");

        if (subjectId == Guid.Empty)
            throw new ArgumentException("مضمون معتبر نیست.");

        Id = Guid.NewGuid();
        TeacherId = teacherId;
        SubjectId = subjectId;
        CreatedAtUtc = DateTime.UtcNow;
        IsActive = true;
    }

    public void Deactivate()
    {
        IsActive = false;
    }

    public void Activate()
    {
        IsActive = true;
    }
}
