using HamrahSchool.Core.Enums;

namespace HamrahSchool.Core.ValueObjects;

public sealed class TimetableEntryDraft
{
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
    public string ShiftName { get; }
    public string SubjectName { get; }
    public string TeacherName { get; }
    public bool IsSupervisorEntry { get; }

    public TimetableEntryDraft(
        Guid classSectionId,
        Guid classSectionShiftAssignmentId,
        Guid timetableShiftId,
        Guid timetablePeriodId,
        Guid gradeSubjectId,
        Guid subjectId,
        Guid teacherId,
        TimetableSchoolDay schoolDay,
        TimetableEntrySourceKind sourceKind,
        Guid? teacherAssignmentId,
        Guid? primaryClassroomAssignmentGroupId,
        int periodNumber,
        TimeOnly startTime,
        TimeOnly endTime,
        string shiftName,
        string subjectName,
        string teacherName,
        bool isSupervisorEntry)
    {
        if (classSectionId == Guid.Empty ||
            classSectionShiftAssignmentId == Guid.Empty ||
            timetableShiftId == Guid.Empty ||
            timetablePeriodId == Guid.Empty ||
            gradeSubjectId == Guid.Empty ||
            subjectId == Guid.Empty ||
            teacherId == Guid.Empty)
        {
            throw new ArgumentException("شناسه‌های ردیف جدول اوقات الزامی است.");
        }
        if (!Enum.IsDefined(schoolDay))
            throw new ArgumentException("روز مکتب معتبر نیست.");
        if (!Enum.IsDefined(sourceKind))
            throw new ArgumentException("منبع ردیف معتبر نیست.");
        if (periodNumber <= 0)
            throw new ArgumentOutOfRangeException(nameof(periodNumber));
        if (endTime <= startTime ||
            endTime - startTime != TimeSpan.FromMinutes(45))
        {
            throw new ArgumentException(
                "هر ردیف جدول اوقات باید دقیقاً ۴۵ دقیقه باشد.");
        }

        ValidateSource(
            sourceKind,
            teacherAssignmentId,
            primaryClassroomAssignmentGroupId);

        ClassSectionId = classSectionId;
        ClassSectionShiftAssignmentId = classSectionShiftAssignmentId;
        TimetableShiftId = timetableShiftId;
        TimetablePeriodId = timetablePeriodId;
        GradeSubjectId = gradeSubjectId;
        SubjectId = subjectId;
        TeacherId = teacherId;
        SchoolDay = schoolDay;
        SourceKind = sourceKind;
        TeacherAssignmentId = teacherAssignmentId;
        PrimaryClassroomAssignmentGroupId =
            primaryClassroomAssignmentGroupId;
        PeriodNumber = periodNumber;
        StartTime = startTime;
        EndTime = endTime;
        ShiftName = RequireText(shiftName, nameof(shiftName));
        SubjectName = RequireText(subjectName, nameof(subjectName));
        TeacherName = RequireText(teacherName, nameof(teacherName));
        IsSupervisorEntry = isSupervisorEntry;
    }

    private static void ValidateSource(
        TimetableEntrySourceKind sourceKind,
        Guid? teacherAssignmentId,
        Guid? primaryClassroomAssignmentGroupId)
    {
        if (sourceKind == TimetableEntrySourceKind.PrimaryClassroomAssignment)
        {
            if (!primaryClassroomAssignmentGroupId.HasValue ||
                primaryClassroomAssignmentGroupId.Value == Guid.Empty ||
                teacherAssignmentId.HasValue)
            {
                throw new ArgumentException(
                    "ردیف ابتدایی باید فقط گروه تخصیص ابتدایی داشته باشد.");
            }
        }
        else if (!teacherAssignmentId.HasValue ||
                 teacherAssignmentId.Value == Guid.Empty ||
                 primaryClassroomAssignmentGroupId.HasValue)
        {
            throw new ArgumentException(
                "ردیف صنف‌های بالاتر باید فقط TeacherAssignment داشته باشد.");
        }
    }

    private static string RequireText(string? value, string parameterName)
    {
        if (string.IsNullOrWhiteSpace(value))
            throw new ArgumentException("متن ردیف الزامی است.", parameterName);
        return value;
    }
}

public sealed class TimetableProposal
{
    public Guid Id { get; }
    public string SourceFingerprint { get; }
    public IReadOnlyList<TimetableEntryDraft> Entries { get; }

    public TimetableProposal(
        Guid id,
        string sourceFingerprint,
        IReadOnlyList<TimetableEntryDraft> entries)
    {
        if (id == Guid.Empty)
            throw new ArgumentException("شناسه پیشنهاد الزامی است.");
        if (!TimetableSourceFingerprint.IsValid(sourceFingerprint))
            throw new ArgumentException(
                "Fingerprint پیشنهاد باید SHA-256 نسخه‌دار معتبر باشد.");
        ArgumentNullException.ThrowIfNull(entries);

        var copied = entries.ToArray();
        if (copied.Length == 0 || copied.Any(entry => entry is null))
            throw new ArgumentException(
                "پیشنهاد باید شامل ردیف‌های معتبر باشد.",
                nameof(entries));

        Id = id;
        SourceFingerprint = sourceFingerprint;
        Entries = Array.AsReadOnly(copied);
    }
}
