using HamrahSchool.Core.Enums;

namespace HamrahSchool.Core.Entities;

public sealed class ClassSupervisorAssignment
{
    public Guid Id { get; private set; }
    public Guid SchoolId { get; private set; }
    public Guid AcademicYearId { get; private set; }
    public Guid ClassSectionId { get; private set; }
    public Guid TeacherId { get; private set; }
    public Guid TeacherAssignmentId { get; private set; }
    public DateTime AssignedAtUtc { get; private set; }
    public DateTime? ChangedAtUtc { get; private set; }
    public bool IsActive { get; private set; }

    private ClassSupervisorAssignment()
    {
    }

    public ClassSupervisorAssignment(
        Guid schoolId,
        Guid academicYearId,
        Guid classSectionId,
        Guid teacherId,
        Guid teacherAssignmentId)
    {
        if (schoolId == Guid.Empty)
            throw new ArgumentException(
                "شناسه مکتب الزامی است.");

        if (academicYearId == Guid.Empty)
            throw new ArgumentException(
                "شناسه سال تعلیمی الزامی است.");

        if (classSectionId == Guid.Empty)
            throw new ArgumentException(
                "شناسه بخش صنفی الزامی است.");

        if (teacherId == Guid.Empty)
            throw new ArgumentException(
                "شناسه استاد الزامی است.");

        if (teacherAssignmentId == Guid.Empty)
            throw new ArgumentException(
                "شناسه تخصیص تدریس الزامی است.");

        Id = Guid.NewGuid();
        SchoolId = schoolId;
        AcademicYearId = academicYearId;
        ClassSectionId = classSectionId;
        TeacherId = teacherId;
        TeacherAssignmentId = teacherAssignmentId;
        AssignedAtUtc = DateTime.UtcNow;
        ChangedAtUtc = null;
        IsActive = true;
    }

    public void ChangeTeacher(
        Guid teacherId,
        Guid teacherAssignmentId,
        AcademicYearStatus academicYearStatus)
    {
        EnsureEditable(academicYearStatus);

        if (teacherId == Guid.Empty)
            throw new ArgumentException(
                "شناسه استاد الزامی است.");

        if (teacherAssignmentId == Guid.Empty)
            throw new ArgumentException(
                "شناسه تخصیص تدریس الزامی است.");

        TeacherId = teacherId;
        TeacherAssignmentId = teacherAssignmentId;
        ChangedAtUtc = DateTime.UtcNow;
    }

    public void Activate(AcademicYearStatus academicYearStatus)
    {
        EnsureEditable(academicYearStatus);
        IsActive = true;
        ChangedAtUtc = DateTime.UtcNow;
    }

    public void Deactivate(AcademicYearStatus academicYearStatus)
    {
        EnsureEditable(academicYearStatus);
        IsActive = false;
        ChangedAtUtc = DateTime.UtcNow;
    }

    public void EnsureEditable(
        AcademicYearStatus academicYearStatus)
    {
        if (academicYearStatus != AcademicYearStatus.Active)
            throw new InvalidOperationException(
                "تخصیص ناظم صنف فقط در سال تعلیمی فعال قابل تغییر است.");
    }
}
