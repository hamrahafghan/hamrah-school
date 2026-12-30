using HamrahSchool.Core.Enums;

namespace HamrahSchool.Core.Entities;

public sealed class ClassSectionShiftAssignment
{
    public Guid Id { get; private set; }
    public Guid SchoolId { get; private set; }
    public Guid AcademicYearId { get; private set; }
    public Guid ClassSectionId { get; private set; }
    public Guid TimetableShiftId { get; private set; }
    public DateTime AssignedAtUtc { get; private set; }
    public DateTime? ChangedAtUtc { get; private set; }
    public bool IsActive { get; private set; }

    private ClassSectionShiftAssignment()
    {
    }

    public ClassSectionShiftAssignment(
        Guid schoolId,
        Guid academicYearId,
        Guid classSectionId,
        Guid timetableShiftId)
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

        if (timetableShiftId == Guid.Empty)
            throw new ArgumentException(
                "شناسه شیفت الزامی است.");

        Id = Guid.NewGuid();
        SchoolId = schoolId;
        AcademicYearId = academicYearId;
        ClassSectionId = classSectionId;
        TimetableShiftId = timetableShiftId;
        AssignedAtUtc = DateTime.UtcNow;
        ChangedAtUtc = null;
        IsActive = true;
    }

    public void ChangeShift(
        Guid timetableShiftId,
        AcademicYearStatus academicYearStatus)
    {
        EnsureEditable(academicYearStatus);

        if (timetableShiftId == Guid.Empty)
            throw new ArgumentException(
                "شناسه شیفت الزامی است.");

        TimetableShiftId = timetableShiftId;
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
                "تخصیص شیفت فقط در سال تعلیمی فعال قابل تغییر است.");
    }
}
