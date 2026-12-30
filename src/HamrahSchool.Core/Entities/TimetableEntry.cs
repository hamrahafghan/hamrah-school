using HamrahSchool.Core.Enums;
using HamrahSchool.Core.ValueObjects;

namespace HamrahSchool.Core.Entities;

public sealed class TimetableEntry
{
    public Guid Id { get; }
    public Guid TimetableVersionId { get; }
    public Guid SchoolId { get; }
    public Guid AcademicYearId { get; }
    public Guid ClassSectionId { get; }
    public Guid ClassSectionShiftAssignmentId { get; }
    public Guid TimetableShiftId { get; }
    public Guid TimetablePeriodId { get; }
    public Guid GradeSubjectId { get; }
    public Guid SubjectId { get; }
    public Guid TeacherId { get; }
    public TimetableSchoolDay SchoolDay { get; }
    public TimetableEntrySourceKind SourceKind { get; }
    public Guid? TeacherAssignmentId { get; }
    public Guid? PrimaryClassroomAssignmentGroupId { get; }
    public int PeriodNumber { get; }
    public TimeOnly StartTime { get; }
    public TimeOnly EndTime { get; }
    public string ShiftName { get; } = string.Empty;
    public string SubjectName { get; } = string.Empty;
    public string TeacherName { get; } = string.Empty;
    public bool IsSupervisorEntry { get; }
    public DateTime CreatedAtUtc { get; }

    private TimetableEntry()
    {
    }

    internal TimetableEntry(
        Guid id,
        Guid timetableVersionId,
        Guid schoolId,
        Guid academicYearId,
        TimetableEntryDraft draft,
        DateTime createdAtUtc)
    {
        if (id == Guid.Empty ||
            timetableVersionId == Guid.Empty ||
            schoolId == Guid.Empty ||
            academicYearId == Guid.Empty)
        {
            throw new ArgumentException("شناسه‌های مالک ردیف الزامی است.");
        }
        ArgumentNullException.ThrowIfNull(draft);
        if (createdAtUtc.Kind != DateTimeKind.Utc)
            throw new ArgumentException("زمان ایجاد ردیف باید UTC باشد.");

        Id = id;
        TimetableVersionId = timetableVersionId;
        SchoolId = schoolId;
        AcademicYearId = academicYearId;
        ClassSectionId = draft.ClassSectionId;
        ClassSectionShiftAssignmentId =
            draft.ClassSectionShiftAssignmentId;
        TimetableShiftId = draft.TimetableShiftId;
        TimetablePeriodId = draft.TimetablePeriodId;
        GradeSubjectId = draft.GradeSubjectId;
        SubjectId = draft.SubjectId;
        TeacherId = draft.TeacherId;
        SchoolDay = draft.SchoolDay;
        SourceKind = draft.SourceKind;
        TeacherAssignmentId = draft.TeacherAssignmentId;
        PrimaryClassroomAssignmentGroupId =
            draft.PrimaryClassroomAssignmentGroupId;
        PeriodNumber = draft.PeriodNumber;
        StartTime = draft.StartTime;
        EndTime = draft.EndTime;
        ShiftName = draft.ShiftName;
        SubjectName = draft.SubjectName;
        TeacherName = draft.TeacherName;
        IsSupervisorEntry = draft.IsSupervisorEntry;
        CreatedAtUtc = createdAtUtc;
    }

    public bool Overlaps(TimeOnly startTime, TimeOnly endTime)
    {
        return StartTime < endTime && startTime < EndTime;
    }
}
