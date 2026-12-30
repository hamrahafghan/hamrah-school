using HamrahSchool.Core.Enums;

namespace HamrahSchool.Core.ValueObjects;

public sealed class TimetableSnapshot
{
    public Guid SnapshotId { get; }
    public Guid TimetableVersionId { get; }
    public Guid SchoolId { get; }
    public Guid AcademicYearId { get; }
    public Guid TimetableSettingsId => Settings.TimetableSettingsId;
    public DateTime CapturedAtUtc { get; }
    public string SourceFingerprint { get; }
    public TimetableSnapshotSettings Settings { get; }
    public IReadOnlyList<TimetableSnapshotSection> Sections { get; }
    public IReadOnlyList<TimetableSnapshotShift> Shifts { get; }
    public IReadOnlyList<TimetableSnapshotBreak> Breaks { get; }
    public IReadOnlyList<TimetableSnapshotGradeSubject> CurriculumSubjects { get; }
    public IReadOnlyList<TimetableSnapshotTeacherCapacity> TeacherCapacities { get; }
    public IReadOnlyList<TimetableSnapshotTeacherAssignment> TeacherAssignments { get; }
    public IReadOnlyList<TimetableSnapshotPrimaryAssignment> PrimaryAssignments { get; }
    public IReadOnlyList<TimetableSnapshotSupervisor> Supervisors { get; }
    public IReadOnlyList<TimetableSnapshotClassSectionShift> SectionShifts { get; }

    internal TimetableSnapshot(
        Guid snapshotId,
        Guid timetableVersionId,
        Guid schoolId,
        Guid academicYearId,
        TimetableSnapshotSettings settings,
        IReadOnlyList<TimetableSnapshotShift> shifts,
        IReadOnlyList<TimetableSnapshotBreak> breaks,
        IReadOnlyList<TimetableSnapshotGradeSubject> curriculumSubjects,
        IReadOnlyList<TimetableSnapshotTeacherCapacity> teacherCapacities,
        IReadOnlyList<TimetableSnapshotTeacherAssignment> teacherAssignments,
        IReadOnlyList<TimetableSnapshotPrimaryAssignment> primaryAssignments,
        IReadOnlyList<TimetableSnapshotSupervisor> supervisors,
        IReadOnlyList<TimetableSnapshotSection> sections,
        IReadOnlyList<TimetableSnapshotClassSectionShift> sectionShifts,
        DateTime? capturedAtUtc = null)
    {
        if (snapshotId == Guid.Empty)
            throw new ArgumentException("شناسه Snapshot الزامی است.");
        if (timetableVersionId == Guid.Empty)
            throw new ArgumentException("شناسه نسخه تقسیم اوقات الزامی است.");
        if (schoolId == Guid.Empty)
            throw new ArgumentException("شناسه مکتب الزامی است.");
        if (academicYearId == Guid.Empty)
            throw new ArgumentException("شناسه سال تعلیمی الزامی است.");

        SnapshotId = snapshotId;
        TimetableVersionId = timetableVersionId;
        SchoolId = schoolId;
        AcademicYearId = academicYearId;
        Settings = settings
            ?? throw new ArgumentNullException(nameof(settings));
        CapturedAtUtc = NormalizeUtc(capturedAtUtc ?? DateTime.UtcNow);
        Sections = CopyRequired(sections, nameof(sections));
        Shifts = CopyRequired(shifts, nameof(shifts));
        Breaks = CopyRequired(breaks, nameof(breaks));
        CurriculumSubjects = CopyRequired(
            curriculumSubjects,
            nameof(curriculumSubjects));
        TeacherCapacities = CopyRequired(
            teacherCapacities,
            nameof(teacherCapacities));
        TeacherAssignments = CopyRequired(
            teacherAssignments,
            nameof(teacherAssignments));
        PrimaryAssignments = CopyRequired(
            primaryAssignments,
            nameof(primaryAssignments));
        Supervisors = CopyRequired(supervisors, nameof(supervisors));
        SectionShifts = CopyRequired(sectionShifts, nameof(sectionShifts));
        SourceFingerprint = TimetableSourceFingerprint.Compute(this);
    }

    public void EnsureMatches(Guid schoolId, Guid academicYearId)
    {
        if (SchoolId != schoolId || AcademicYearId != academicYearId)
            throw new InvalidOperationException(
                "Snapshot متعلق به این مکتب و سال تعلیمی نیست.");
    }

    private static IReadOnlyList<T> CopyRequired<T>(
        IReadOnlyList<T>? values,
        string parameterName)
        where T : class
    {
        if (values is null)
            throw new ArgumentNullException(parameterName);

        var copy = values.ToArray();
        if (copy.Any(item => item is null))
            throw new ArgumentException(
                "مجموعه Snapshot نمی‌تواند مقدار خالی داشته باشد.",
                parameterName);

        return Array.AsReadOnly(copy);
    }

    private static DateTime NormalizeUtc(DateTime value)
    {
        if (value.Kind == DateTimeKind.Unspecified)
            throw new ArgumentException(
                "زمان Snapshot باید UTC یا زمان مشخص‌شده باشد.");

        return DateTime.SpecifyKind(
            value.Kind == DateTimeKind.Local
                ? value.ToUniversalTime()
                : value,
            DateTimeKind.Utc);
    }
}

public sealed class TimetableSnapshotSettings
{
    public Guid TimetableSettingsId { get; }
    public int SchoolDayCount { get; }
    public int PeriodDurationMinutes { get; }
    public bool IsActive { get; }

    public TimetableSnapshotSettings(
        Guid timetableSettingsId,
        int schoolDayCount,
        int periodDurationMinutes,
        bool isActive = true)
    {
        if (timetableSettingsId == Guid.Empty)
            throw new ArgumentException("شناسه تنظیمات الزامی است.");
        if (schoolDayCount != 6)
            throw new ArgumentException("تعداد روزهای Snapshot باید شش باشد.");
        if (periodDurationMinutes != 45)
            throw new ArgumentException("مدت دوره Snapshot باید ۴۵ دقیقه باشد.");

        TimetableSettingsId = timetableSettingsId;
        SchoolDayCount = schoolDayCount;
        PeriodDurationMinutes = periodDurationMinutes;
        IsActive = isActive;
    }
}

public sealed class TimetableSnapshotSection
{
    public Guid SchoolId { get; }
    public Guid AcademicYearId { get; }
    public Guid ClassSectionId { get; }
    public Guid? CurriculumPlanId { get; }
    public int GradeNumber { get; }
    public string SectionName { get; }
    public string CurriculumPlanName { get; }
    public int CurriculumPlanVersionNumber { get; }

    public TimetableSnapshotSection(
        Guid schoolId,
        Guid academicYearId,
        Guid classSectionId,
        int gradeNumber,
        string sectionName,
        Guid? curriculumPlanId = null,
        string? curriculumPlanName = null,
        int curriculumPlanVersionNumber = 0)
    {
        if (schoolId == Guid.Empty ||
            academicYearId == Guid.Empty ||
            classSectionId == Guid.Empty)
        {
            throw new ArgumentException("شناسه‌های صنف Snapshot الزامی است.");
        }

        if (curriculumPlanId == Guid.Empty)
            throw new ArgumentException("شناسه نصاب صنف معتبر نیست.");

        if (gradeNumber is < 1 or > 12)
            throw new ArgumentOutOfRangeException(nameof(gradeNumber));

        if (string.IsNullOrWhiteSpace(sectionName))
            throw new ArgumentException("نام صنف الزامی است.", nameof(sectionName));

        if (curriculumPlanId.HasValue)
        {
            if (string.IsNullOrWhiteSpace(curriculumPlanName))
                throw new ArgumentException("نام نصاب الزامی است.", nameof(curriculumPlanName));

            if (curriculumPlanVersionNumber <= 0)
                throw new ArgumentOutOfRangeException(nameof(curriculumPlanVersionNumber));
        }
        else if (!string.IsNullOrWhiteSpace(curriculumPlanName) ||
                 curriculumPlanVersionNumber != 0)
        {
            throw new ArgumentException("اطلاعات نصاب بدون شناسه نصاب معتبر نیست.");
        }

        SchoolId = schoolId;
        AcademicYearId = academicYearId;
        ClassSectionId = classSectionId;
        CurriculumPlanId = curriculumPlanId;
        GradeNumber = gradeNumber;
        SectionName = sectionName.Trim();
        CurriculumPlanName = curriculumPlanName?.Trim() ?? string.Empty;
        CurriculumPlanVersionNumber = curriculumPlanVersionNumber;
    }
}

public sealed class TimetableSnapshotShift
{
    public Guid TimetableSettingsId { get; }
    public Guid SchoolId { get; }
    public Guid TimetableShiftId { get; }
    public string Name { get; }
    public string NormalizedName { get; }
    public int SortOrder { get; }
    public TimeOnly? StartTime { get; }
    public TimeOnly? EndTime { get; }
    public bool IsActive { get; }
    public IReadOnlyList<TimetableSnapshotPeriod> Periods { get; }

    public TimetableSnapshotShift(
        Guid timetableSettingsId,
        Guid schoolId,
        Guid timetableShiftId,
        string name,
        int sortOrder,
        TimeOnly? startTime,
        TimeOnly? endTime,
        IReadOnlyList<TimetableSnapshotPeriod> periods,
        bool isActive = true)
    {
        if (timetableSettingsId == Guid.Empty ||
            schoolId == Guid.Empty ||
            timetableShiftId == Guid.Empty)
        {
            throw new ArgumentException("شناسه تنظیمات، مکتب یا شیفت معتبر نیست.");
        }
        if (sortOrder <= 0)
            throw new ArgumentOutOfRangeException(nameof(sortOrder));
        if (startTime.HasValue != endTime.HasValue ||
            startTime.HasValue && endTime <= startTime)
        {
            throw new ArgumentException("محدوده زمانی شیفت معتبر نیست.");
        }
        if (periods is null)
            throw new ArgumentNullException(nameof(periods));

        TimetableSettingsId = timetableSettingsId;
        SchoolId = schoolId;
        TimetableShiftId = timetableShiftId;
        Name = name ?? throw new ArgumentNullException(nameof(name));
        NormalizedName = ShiftNameCanonicalizerV1.Normalize(name);
        SortOrder = sortOrder;
        StartTime = startTime;
        EndTime = endTime;
        IsActive = isActive;
        Periods = Copy(periods);
    }

    private static IReadOnlyList<TimetableSnapshotPeriod> Copy(
        IReadOnlyList<TimetableSnapshotPeriod> periods)
    {
        var copy = periods.ToArray();
        if (copy.Any(period => period is null))
            throw new ArgumentException(
                "مجموعه دوره‌ها نمی‌تواند مقدار خالی داشته باشد.");
        return Array.AsReadOnly(copy);
    }
}

public sealed class TimetableSnapshotPeriod
{
    public Guid TimetablePeriodId { get; }
    public Guid TimetableShiftId { get; }
    public int PeriodNumber { get; }
    public TimeOnly StartTime { get; }
    public TimeOnly EndTime { get; }
    public bool IsActive { get; }

    public TimetableSnapshotPeriod(
        Guid timetablePeriodId,
        Guid timetableShiftId,
        int periodNumber,
        TimeOnly startTime,
        TimeOnly endTime,
        bool isActive = true)
    {
        if (timetablePeriodId == Guid.Empty ||
            timetableShiftId == Guid.Empty)
        {
            throw new ArgumentException("شناسه دوره یا شیفت معتبر نیست.");
        }
        if (periodNumber <= 0)
            throw new ArgumentOutOfRangeException(nameof(periodNumber));
        if (endTime <= startTime ||
            endTime - startTime != TimeSpan.FromMinutes(45))
        {
            throw new ArgumentException("دوره Snapshot باید دقیقاً ۴۵ دقیقه باشد.");
        }

        TimetablePeriodId = timetablePeriodId;
        TimetableShiftId = timetableShiftId;
        PeriodNumber = periodNumber;
        StartTime = startTime;
        EndTime = endTime;
        IsActive = isActive;
    }
}

public sealed class TimetableSnapshotBreak
{
    public Guid TimetableBreakId { get; }
    public Guid TimetableShiftId { get; }
    public string Name { get; }
    public TimeOnly StartTime { get; }
    public TimeOnly EndTime { get; }
    public int? AfterPeriodNumber { get; }
    public bool IsActive { get; }

    public TimetableSnapshotBreak(
        Guid timetableBreakId,
        Guid timetableShiftId,
        string name,
        TimeOnly startTime,
        TimeOnly endTime,
        int? afterPeriodNumber,
        bool isActive = true)
    {
        if (timetableBreakId == Guid.Empty ||
            timetableShiftId == Guid.Empty)
        {
            throw new ArgumentException("شناسه وقفه یا شیفت معتبر نیست.");
        }
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("نام وقفه الزامی است.");
        if (endTime <= startTime)
            throw new ArgumentException("زمان وقفه معتبر نیست.");
        if (afterPeriodNumber is <= 0)
            throw new ArgumentOutOfRangeException(nameof(afterPeriodNumber));

        TimetableBreakId = timetableBreakId;
        TimetableShiftId = timetableShiftId;
        Name = name.Trim();
        StartTime = startTime;
        EndTime = endTime;
        AfterPeriodNumber = afterPeriodNumber;
        IsActive = isActive;
    }
}

public sealed class TimetableSnapshotGradeSubject
{
    public Guid CurriculumPlanId { get; }
    public Guid GradeSubjectId { get; }
    public Guid SubjectId { get; }
    public string SubjectCode { get; }
    public string SubjectName { get; }
    public int GradeNumber { get; }
    public int WeeklyHours { get; }
    public bool IsActive { get; }

    public TimetableSnapshotGradeSubject(
        Guid curriculumPlanId,
        Guid gradeSubjectId,
        Guid subjectId,
        string subjectCode,
        string subjectName,
        int gradeNumber,
        int weeklyHours,
        bool isActive)
    {
        if (curriculumPlanId == Guid.Empty ||
            gradeSubjectId == Guid.Empty ||
            subjectId == Guid.Empty)
        {
            throw new ArgumentException("شناسه نصاب یا مضمون معتبر نیست.");
        }
        if (gradeNumber is < 1 or > 12)
            throw new ArgumentOutOfRangeException(nameof(gradeNumber));
        if (weeklyHours is < 1 or > 40)
            throw new ArgumentOutOfRangeException(nameof(weeklyHours));

        CurriculumPlanId = curriculumPlanId;
        GradeSubjectId = gradeSubjectId;
        SubjectId = subjectId;
        SubjectCode = RequireText(subjectCode, nameof(subjectCode));
        SubjectName = RequireText(subjectName, nameof(subjectName));
        GradeNumber = gradeNumber;
        WeeklyHours = weeklyHours;
        IsActive = isActive;
    }

    private static string RequireText(string? value, string parameterName)
    {
        if (string.IsNullOrWhiteSpace(value))
            throw new ArgumentException("متن الزامی است.", parameterName);
        return value.Trim();
    }
}

public sealed class TimetableSnapshotTeacherCapacity
{
    public Guid TeacherId { get; }
    public string TeacherNumber { get; }
    public string TeacherName { get; }
    public int WeeklyTeachingHours { get; }
    public bool IsActive { get; }

    public TimetableSnapshotTeacherCapacity(
        Guid teacherId,
        string teacherNumber,
        string teacherName,
        int weeklyTeachingHours,
        bool isActive = true)
    {
        if (teacherId == Guid.Empty)
            throw new ArgumentException("شناسه استاد الزامی است.");

        if (weeklyTeachingHours is < 3 or > 36)
            throw new ArgumentOutOfRangeException(nameof(weeklyTeachingHours));

        if (string.IsNullOrWhiteSpace(teacherNumber))
            throw new ArgumentException("شماره استاد الزامی است.", nameof(teacherNumber));

        if (string.IsNullOrWhiteSpace(teacherName))
            throw new ArgumentException("نام استاد الزامی است.", nameof(teacherName));

        TeacherId = teacherId;
        TeacherNumber = teacherNumber.Trim();
        TeacherName = teacherName.Trim();
        WeeklyTeachingHours = weeklyTeachingHours;
        IsActive = isActive;
    }
}

public sealed class TimetableSnapshotTeacherAssignment
{
    public Guid TeacherAssignmentId { get; }
    public Guid SchoolId { get; }
    public Guid AcademicYearId { get; }
    public Guid ClassSectionId { get; }
    public Guid GradeSubjectId { get; }
    public Guid SubjectId { get; }
    public Guid TeacherId { get; }
    public string TeacherNumber { get; }
    public string TeacherName { get; }
    public bool IsActive { get; }

    public TimetableSnapshotTeacherAssignment(
        Guid teacherAssignmentId,
        Guid schoolId,
        Guid academicYearId,
        Guid classSectionId,
        Guid gradeSubjectId,
        Guid subjectId,
        Guid teacherId,
        string teacherNumber,
        string teacherName,
        bool isActive)
    {
        if (teacherAssignmentId == Guid.Empty ||
            schoolId == Guid.Empty ||
            academicYearId == Guid.Empty ||
            classSectionId == Guid.Empty ||
            gradeSubjectId == Guid.Empty ||
            subjectId == Guid.Empty ||
            teacherId == Guid.Empty)
        {
            throw new ArgumentException("اطلاعات تخصیص استاد معتبر نیست.");
        }

        TeacherAssignmentId = teacherAssignmentId;
        SchoolId = schoolId;
        AcademicYearId = academicYearId;
        ClassSectionId = classSectionId;
        GradeSubjectId = gradeSubjectId;
        SubjectId = subjectId;
        TeacherId = teacherId;
        TeacherNumber = RequireText(teacherNumber, nameof(teacherNumber));
        TeacherName = RequireText(teacherName, nameof(teacherName));
        IsActive = isActive;
    }

    private static string RequireText(string? value, string parameterName)
    {
        if (string.IsNullOrWhiteSpace(value))
            throw new ArgumentException("متن الزامی است.", parameterName);
        return value.Trim();
    }
}

public sealed class TimetableSnapshotPrimaryAssignment
{
    public Guid PrimaryClassroomAssignmentGroupId { get; }
    public Guid SchoolId { get; }
    public Guid AcademicYearId { get; }
    public Guid ClassSectionId { get; }
    public Guid TeacherId { get; }
    public string TeacherNumber { get; }
    public string TeacherName { get; }
    public bool IsActive { get; }

    public TimetableSnapshotPrimaryAssignment(
        Guid primaryClassroomAssignmentGroupId,
        Guid schoolId,
        Guid academicYearId,
        Guid classSectionId,
        Guid teacherId,
        string teacherNumber,
        string teacherName,
        bool isActive)
    {
        if (primaryClassroomAssignmentGroupId == Guid.Empty ||
            schoolId == Guid.Empty ||
            academicYearId == Guid.Empty ||
            classSectionId == Guid.Empty ||
            teacherId == Guid.Empty)
        {
            throw new ArgumentException(
                "اطلاعات تخصیص صنف ابتدایی معتبر نیست.");
        }

        PrimaryClassroomAssignmentGroupId =
            primaryClassroomAssignmentGroupId;
        SchoolId = schoolId;
        AcademicYearId = academicYearId;
        ClassSectionId = classSectionId;
        TeacherId = teacherId;
        TeacherNumber = RequireText(teacherNumber, nameof(teacherNumber));
        TeacherName = RequireText(teacherName, nameof(teacherName));
        IsActive = isActive;
    }

    private static string RequireText(string? value, string parameterName)
    {
        if (string.IsNullOrWhiteSpace(value))
            throw new ArgumentException("متن الزامی است.", parameterName);
        return value.Trim();
    }
}

public sealed class TimetableSnapshotSupervisor
{
    public Guid? ClassSupervisorAssignmentId { get; }
    public Guid SchoolId { get; }
    public Guid AcademicYearId { get; }
    public Guid ClassSectionId { get; }
    public Guid TeacherId { get; }
    public TimetableEntrySourceKind SourceKind { get; }
    public Guid? PrimaryClassroomAssignmentGroupId { get; }
    public Guid? TeacherAssignmentId { get; }
    public string TeacherName { get; }
    public bool IsActive { get; }

    public TimetableSnapshotSupervisor(
        Guid? classSupervisorAssignmentId,
        Guid schoolId,
        Guid academicYearId,
        Guid classSectionId,
        Guid teacherId,
        TimetableEntrySourceKind sourceKind,
        Guid? primaryClassroomAssignmentGroupId,
        Guid? teacherAssignmentId,
        string teacherName,
        bool isActive)
    {
        if (classSupervisorAssignmentId == Guid.Empty ||
            schoolId == Guid.Empty ||
            academicYearId == Guid.Empty ||
            classSectionId == Guid.Empty ||
            teacherId == Guid.Empty)
        {
            throw new ArgumentException("اطلاعات سرپرست صنف معتبر نیست.");
        }

        if (!Enum.IsDefined(sourceKind))
            throw new ArgumentException("منبع سرپرست معتبر نیست.");

        ValidateSource(
            sourceKind,
            classSupervisorAssignmentId,
            primaryClassroomAssignmentGroupId,
            teacherAssignmentId);

        ClassSupervisorAssignmentId = classSupervisorAssignmentId;
        SchoolId = schoolId;
        AcademicYearId = academicYearId;
        ClassSectionId = classSectionId;
        TeacherId = teacherId;
        SourceKind = sourceKind;
        PrimaryClassroomAssignmentGroupId =
            primaryClassroomAssignmentGroupId;
        TeacherAssignmentId = teacherAssignmentId;
        TeacherName = RequireText(teacherName, nameof(teacherName));
        IsActive = isActive;
    }

    private static void ValidateSource(
        TimetableEntrySourceKind sourceKind,
        Guid? classSupervisorAssignmentId,
        Guid? primaryGroupId,
        Guid? teacherAssignmentId)
    {
        var valid = sourceKind switch
        {
            TimetableEntrySourceKind.PrimaryClassroomAssignment =>
                !classSupervisorAssignmentId.HasValue &&
                primaryGroupId.HasValue &&
                primaryGroupId != Guid.Empty &&
                !teacherAssignmentId.HasValue,

            TimetableEntrySourceKind.TeacherAssignment =>
                classSupervisorAssignmentId.HasValue &&
                classSupervisorAssignmentId != Guid.Empty &&
                !primaryGroupId.HasValue &&
                teacherAssignmentId.HasValue &&
                teacherAssignmentId != Guid.Empty,

            _ => false
        };

        if (!valid)
            throw new ArgumentException("منبع سرپرست صنف معتبر نیست.");
    }

    private static string RequireText(string? value, string parameterName)
    {
        if (string.IsNullOrWhiteSpace(value))
            throw new ArgumentException("متن الزامی است.", parameterName);
        return value.Trim();
    }
}

public sealed class TimetableSnapshotClassSectionShift
{
    public Guid ClassSectionShiftAssignmentId { get; }
    public Guid SchoolId { get; }
    public Guid AcademicYearId { get; }
    public Guid ClassSectionId { get; }
    public Guid TimetableShiftId { get; }
    public string ShiftName { get; }
    public int GradeNumber { get; }
    public bool IsActive { get; }

    public TimetableSnapshotClassSectionShift(
        Guid classSectionShiftAssignmentId,
        Guid schoolId,
        Guid academicYearId,
        Guid classSectionId,
        Guid timetableShiftId,
        string shiftName,
        int gradeNumber,
        bool isActive)
    {
        if (classSectionShiftAssignmentId == Guid.Empty ||
            schoolId == Guid.Empty ||
            academicYearId == Guid.Empty ||
            classSectionId == Guid.Empty ||
            timetableShiftId == Guid.Empty)
        {
            throw new ArgumentException("اطلاعات تخصیص شیفت معتبر نیست.");
        }
        if (gradeNumber is < 1 or > 12)
            throw new ArgumentOutOfRangeException(nameof(gradeNumber));

        ClassSectionShiftAssignmentId = classSectionShiftAssignmentId;
        SchoolId = schoolId;
        AcademicYearId = academicYearId;
        ClassSectionId = classSectionId;
        TimetableShiftId = timetableShiftId;
        ShiftName = shiftName
            ?? throw new ArgumentNullException(nameof(shiftName));
        _ = ShiftNameCanonicalizerV1.Normalize(shiftName);
        GradeNumber = gradeNumber;
        IsActive = isActive;
    }
}
