namespace HamrahSchool.Core.Entities;

public class TeacherAssignment
{
    public Guid Id { get; private set; }

    public Guid AcademicYearId { get; private set; }

    public Guid ClassSectionId { get; private set; }

    public Guid GradeSubjectId { get; private set; }

    public Guid TeacherId { get; private set; }

    public Guid? PrimaryClassroomAssignmentGroupId { get; private set; }

    public DateTime CreatedAtUtc { get; private set; }

    public bool IsActive { get; private set; }

    private TeacherAssignment()
    {
    }

    public TeacherAssignment(
        Guid academicYearId,
        Guid classSectionId,
        Guid gradeSubjectId,
        Guid teacherId,
        Guid? primaryClassroomAssignmentGroupId = null)
    {
        if (academicYearId == Guid.Empty)
            throw new ArgumentException("سال تعلیمی معتبر نیست.");

        if (classSectionId == Guid.Empty)
            throw new ArgumentException("بخش صنفی معتبر نیست.");

        if (gradeSubjectId == Guid.Empty)
            throw new ArgumentException("مضمون صنفی معتبر نیست.");

        if (teacherId == Guid.Empty)
            throw new ArgumentException("استاد معتبر نیست.");

        Id = Guid.NewGuid();
        AcademicYearId = academicYearId;
        ClassSectionId = classSectionId;
        GradeSubjectId = gradeSubjectId;
        TeacherId = teacherId;
        PrimaryClassroomAssignmentGroupId = primaryClassroomAssignmentGroupId;
        CreatedAtUtc = DateTime.UtcNow;
        IsActive = true;
    }

    public void Deactivate()
    {
        IsActive = false;
    }
}
