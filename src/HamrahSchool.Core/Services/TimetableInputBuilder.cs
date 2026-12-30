using HamrahSchool.Core.Enums;
using HamrahSchool.Core.ValueObjects;

namespace HamrahSchool.Core.Services;

public enum TimetableInputBuildErrorCode
{
    InvalidSnapshot,
    MissingSection,
    InvalidGrade,
    MissingSectionShift,
    InvalidSectionShift,
    InsufficientPeriods,
    MissingFirstPeriod,
    MissingCurriculumSubjects,
    CurriculumSessionCountMismatch,
    MissingPrimaryAssignment,
    InvalidPrimaryAssignment,
    MissingTeacherAssignment,
    DuplicateTeacherAssignment,
    InvalidTeacherAssignment,
    InvalidSupervisor,
    MissingTeacherCapacity,
    InvalidTeacherCapacity,
    TeacherCapacityExceeded,
    SupervisorSubjectDemandInsufficient
}

public sealed record TimetableInputBuildError(
    TimetableInputBuildErrorCode Code,
    string Message,
    Guid? ClassSectionId = null,
    Guid? TeacherId = null,
    Guid? GradeSubjectId = null);

public sealed class TimetableInputBuildResult
{
    public bool IsSuccess => Input is not null && Errors.Count == 0;
    public TimetableInput? Input { get; }
    public IReadOnlyList<TimetableInputBuildError> Errors { get; }

    internal TimetableInputBuildResult(
        TimetableInput? input,
        IEnumerable<TimetableInputBuildError> errors)
    {
        Input = input;
        Errors = Array.AsReadOnly(errors.ToArray());
    }
}

public sealed class TimetableInput
{
    public Guid SnapshotId { get; }
    public Guid SchoolId { get; }
    public Guid AcademicYearId { get; }
    public Guid TimetableSettingsId { get; }
    public string SourceFingerprint { get; }
    public int SchoolDayCount { get; }
    public int PeriodDurationMinutes { get; }
    public IReadOnlyList<TimetableInputSection> Sections { get; }
    public IReadOnlyList<TimetableInputShift> Shifts { get; }
    public IReadOnlyList<TimetableInputPeriod> Periods { get; }
    public IReadOnlyList<TimetableInputBreak> Breaks { get; }
    public IReadOnlyList<TimetableInputTeachingAssignment> TeachingAssignments { get; }
    public IReadOnlyList<TimetableInputTeacher> Teachers { get; }
    public IReadOnlyList<TimetableInputSupervisorFirstPeriod>
        SupervisorFirstPeriods { get; }

    internal TimetableInput(
        TimetableSnapshot snapshot,
        IEnumerable<TimetableInputSection> sections,
        IEnumerable<TimetableInputShift> shifts,
        IEnumerable<TimetableInputPeriod> periods,
        IEnumerable<TimetableInputBreak> breaks,
        IEnumerable<TimetableInputTeachingAssignment> teachingAssignments,
        IEnumerable<TimetableInputTeacher> teachers,
        IEnumerable<TimetableInputSupervisorFirstPeriod> supervisorFirstPeriods)
    {
        SnapshotId = snapshot.SnapshotId;
        SchoolId = snapshot.SchoolId;
        AcademicYearId = snapshot.AcademicYearId;
        TimetableSettingsId = snapshot.TimetableSettingsId;
        SourceFingerprint = snapshot.SourceFingerprint;
        SchoolDayCount = snapshot.Settings.SchoolDayCount;
        PeriodDurationMinutes = snapshot.Settings.PeriodDurationMinutes;
        Sections = Copy(sections);
        Shifts = Copy(shifts);
        Periods = Copy(periods);
        Breaks = Copy(breaks);
        TeachingAssignments = Copy(teachingAssignments);
        Teachers = Copy(teachers);
        SupervisorFirstPeriods = Copy(supervisorFirstPeriods);
    }

    private static IReadOnlyList<T> Copy<T>(IEnumerable<T> values) =>
        Array.AsReadOnly(values.ToArray());
}

public sealed record TimetableInputSection(
    Guid ClassSectionId,
    int GradeNumber,
    Guid TimetableShiftId,
    string ShiftName,
    string NormalizedShiftName,
    int SessionsPerDay,
    int SessionsPerWeek);

public sealed record TimetableInputShift(
    Guid TimetableShiftId,
    string Name,
    string NormalizedName,
    int SortOrder,
    TimeOnly? StartTime,
    TimeOnly? EndTime);

public sealed record TimetableInputPeriod(
    Guid TimetableShiftId,
    Guid TimetablePeriodId,
    int PeriodNumber,
    TimeOnly StartTime,
    TimeOnly EndTime);

public sealed record TimetableInputBreak(
    Guid TimetableShiftId,
    Guid TimetableBreakId,
    string Name,
    TimeOnly StartTime,
    TimeOnly EndTime,
    int? AfterPeriodNumber);

public sealed record TimetableInputTeachingAssignment(
    Guid ClassSectionId,
    int GradeNumber,
    Guid GradeSubjectId,
    Guid SubjectId,
    string SubjectCode,
    string SubjectName,
    int WeeklySessions,
    Guid TeacherId,
    string TeacherNumber,
    string TeacherName,
    TimetableEntrySourceKind SourceKind,
    Guid? TeacherAssignmentId,
    Guid? PrimaryClassroomAssignmentGroupId);

public sealed record TimetableInputTeacher(
    Guid TeacherId,
    string TeacherNumber,
    string TeacherName,
    int WeeklyCapacity,
    int AssignedWeeklySessions,
    int RemainingWeeklyCapacity);

public sealed record TimetableInputSupervisorFirstPeriod(
    Guid ClassSectionId,
    TimetableSchoolDay SchoolDay,
    Guid TimetableShiftId,
    Guid TimetablePeriodId,
    int PeriodNumber,
    Guid TeacherId,
    TimetableEntrySourceKind SourceKind,
    Guid? TeacherAssignmentId,
    Guid? PrimaryClassroomAssignmentGroupId,
    Guid? GradeSubjectId);

public sealed class TimetableInputBuilder
{
    private const int SchoolDayCount = 6;
    private const int FirstPeriodNumber = 1;

    private readonly TimetableSnapshotValidator _snapshotValidator;

    public TimetableInputBuilder(
        TimetableSnapshotValidator? snapshotValidator = null)
    {
        _snapshotValidator =
            snapshotValidator ?? new TimetableSnapshotValidator();
    }

    public TimetableInputBuildResult Build(TimetableSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);

        var errors = new List<TimetableInputBuildError>();
        var sections = new List<TimetableInputSection>();
        var shifts = new Dictionary<Guid, TimetableInputShift>();
        var periods = new Dictionary<Guid, TimetableInputPeriod>();
        var breaks = new Dictionary<Guid, TimetableInputBreak>();
        var teachingAssignments =
            new List<TimetableInputTeachingAssignment>();
        var supervisorFirstPeriods =
            new List<TimetableInputSupervisorFirstPeriod>();

        var shiftsById = snapshot.Shifts
            .GroupBy(shift => shift.TimetableShiftId)
            .ToDictionary(group => group.Key, group => group.First());
        var activeCurriculumByGradeSubject = snapshot.CurriculumSubjects
            .Where(subject => subject.IsActive)
            .GroupBy(subject => subject.GradeSubjectId)
            .ToDictionary(group => group.Key, group => group.ToArray());
        var capacitiesByTeacher = snapshot.TeacherCapacities
            .GroupBy(capacity => capacity.TeacherId)
            .ToDictionary(group => group.Key, group => group.First());
        var activeAssignmentsBySection = snapshot.TeacherAssignments
            .Where(assignment => assignment.IsActive)
            .GroupBy(assignment => assignment.ClassSectionId)
            .ToDictionary(group => group.Key, group => group.ToArray());
        var activePrimaryAssignmentsBySection = snapshot.PrimaryAssignments
            .Where(assignment => assignment.IsActive)
            .GroupBy(assignment => assignment.ClassSectionId)
            .ToDictionary(group => group.Key, group => group.ToArray());
        var activeSupervisorsBySection = snapshot.Supervisors
            .Where(supervisor => supervisor.IsActive)
            .GroupBy(supervisor => supervisor.ClassSectionId)
            .ToDictionary(group => group.Key, group => group.ToArray());

        foreach (var section in snapshot.Sections
                     .OrderBy(section => section.ClassSectionId))
        {
            if (section.GradeNumber is < 1 or > 12)
            {
                AddError(
                    TimetableInputBuildErrorCode.InvalidGrade,
                    "درجه صنف باید بین ۱ تا ۱۲ باشد.",
                    section.ClassSectionId);
                continue;
            }

            var sectionShifts = snapshot.SectionShifts
                .Where(assignment =>
                    assignment.IsActive &&
                    assignment.ClassSectionId == section.ClassSectionId)
                .ToArray();
            if (sectionShifts.Length != 1)
            {
                AddError(
                    TimetableInputBuildErrorCode.MissingSectionShift,
                    "برای هر صنف دقیقاً یک تخصیص شیفت فعال لازم است.",
                    section.ClassSectionId);
                continue;
            }

            var sectionShift = sectionShifts[0];
            if (!shiftsById.TryGetValue(
                    sectionShift.TimetableShiftId,
                    out var shift) ||
                !shift.IsActive ||
                !StringComparer.Ordinal.Equals(
                    shift.Name,
                    sectionShift.ShiftName))
            {
                AddError(
                    TimetableInputBuildErrorCode.InvalidSectionShift,
                    "تخصیص شیفت صنف به شیفت فعال و هم‌نام Snapshot ارجاع نمی‌دهد.",
                    section.ClassSectionId);
                continue;
            }

            var normalizedShiftName =
                ShiftNameCanonicalizerV1.Normalize(shift.Name);
            if (!StringComparer.Ordinal.Equals(
                    normalizedShiftName,
                    shift.NormalizedName))
            {
                AddError(
                    TimetableInputBuildErrorCode.InvalidSectionShift,
                    "نام نرمال‌شده شیفت با Canonicalizer سازگار نیست.",
                    section.ClassSectionId);
                continue;
            }

            var (sessionsPerDay, sessionsPerWeek) =
                GetSessionCounts(section.GradeNumber);
            var activePeriods = shift.Periods
                .Where(period => period.IsActive)
                .OrderBy(period => period.PeriodNumber)
                .ThenBy(period => period.TimetablePeriodId)
                .ToArray();

            if (activePeriods.Length < sessionsPerDay)
            {
                AddError(
                    TimetableInputBuildErrorCode.InsufficientPeriods,
                    "شیفت صنف دوره فعال کافی برای جلسات روزانه ندارد.",
                    section.ClassSectionId);
            }

            var firstPeriod = activePeriods.FirstOrDefault(
                period => period.PeriodNumber == FirstPeriodNumber);
            if (firstPeriod is null)
            {
                AddError(
                    TimetableInputBuildErrorCode.MissingFirstPeriod,
                    "دوره اول فعال برای جلسه سرپرست موجود نیست.",
                    section.ClassSectionId);
            }

            sections.Add(new TimetableInputSection(
                section.ClassSectionId,
                section.GradeNumber,
                shift.TimetableShiftId,
                shift.Name,
                normalizedShiftName,
                sessionsPerDay,
                sessionsPerWeek));
            shifts.TryAdd(
                shift.TimetableShiftId,
                new TimetableInputShift(
                    shift.TimetableShiftId,
                    shift.Name,
                    normalizedShiftName,
                    shift.SortOrder,
                    shift.StartTime,
                    shift.EndTime));
            foreach (var period in activePeriods)
            {
                periods.TryAdd(
                    period.TimetablePeriodId,
                    new TimetableInputPeriod(
                        shift.TimetableShiftId,
                        period.TimetablePeriodId,
                        period.PeriodNumber,
                        period.StartTime,
                        period.EndTime));
            }

            foreach (var breakTime in snapshot.Breaks
                         .Where(breakTime =>
                             breakTime.IsActive &&
                             breakTime.TimetableShiftId ==
                             shift.TimetableShiftId)
                         .OrderBy(breakTime => breakTime.StartTime)
                         .ThenBy(breakTime => breakTime.TimetableBreakId))
            {
                breaks.TryAdd(
                    breakTime.TimetableBreakId,
                    new TimetableInputBreak(
                        breakTime.TimetableShiftId,
                        breakTime.TimetableBreakId,
                        breakTime.Name,
                        breakTime.StartTime,
                        breakTime.EndTime,
                        breakTime.AfterPeriodNumber));
            }

            var activeSubjects = snapshot.CurriculumSubjects
                .Where(subject =>
                    subject.IsActive &&
                    subject.CurriculumPlanId == section.CurriculumPlanId &&
                    subject.GradeNumber == section.GradeNumber)
                .OrderBy(subject => subject.GradeSubjectId)
                .ToArray();
            if (activeSubjects.Length == 0)
            {
                AddError(
                    TimetableInputBuildErrorCode.MissingCurriculumSubjects,
                    "برای درجه صنف مضمون فعال نصاب موجود نیست.",
                    section.ClassSectionId);
                continue;
            }

            if (activeSubjects.Sum(subject => (long)subject.WeeklyHours) !=
                sessionsPerWeek)
            {
                AddError(
                    TimetableInputBuildErrorCode.CurriculumSessionCountMismatch,
                    $"مجموع جلسات نصاب باید دقیقاً {sessionsPerWeek} جلسه در هفته باشد.",
                    section.ClassSectionId);
            }

            if (section.GradeNumber is >= 1 and <= 3)
            {
                var primaryAssignments =
                    activePrimaryAssignmentsBySection.GetValueOrDefault(
                        section.ClassSectionId,
                        []);
                if (primaryAssignments.Length == 0)
                {
                    AddError(
                        TimetableInputBuildErrorCode.MissingPrimaryAssignment,
                        "برای صنف ۱ تا ۳ دقیقاً یک گروه تخصیص فعال لازم است.",
                        section.ClassSectionId);
                    continue;
                }
                if (primaryAssignments.Length != 1)
                {
                    AddError(
                        TimetableInputBuildErrorCode.InvalidPrimaryAssignment,
                        "برای صنف ۱ تا ۳ بیش از یک گروه تخصیص فعال وجود دارد.",
                        section.ClassSectionId);
                    continue;
                }

                var primaryAssignment = primaryAssignments[0];
                foreach (var subject in activeSubjects)
                {
                    teachingAssignments.Add(new TimetableInputTeachingAssignment(
                        section.ClassSectionId,
                        section.GradeNumber,
                        subject.GradeSubjectId,
                        subject.SubjectId,
                        subject.SubjectCode,
                        subject.SubjectName,
                        subject.WeeklyHours,
                        primaryAssignment.TeacherId,
                        primaryAssignment.TeacherNumber,
                        primaryAssignment.TeacherName,
                        TimetableEntrySourceKind.PrimaryClassroomAssignment,
                        null,
                        primaryAssignment.PrimaryClassroomAssignmentGroupId));
                }

                if (firstPeriod is not null)
                {
                    AddSupervisorFirstPeriods(
                        section,
                        shift,
                        firstPeriod,
                        primaryAssignment.TeacherId,
                        TimetableEntrySourceKind.PrimaryClassroomAssignment,
                        null,
                        primaryAssignment.PrimaryClassroomAssignmentGroupId,
                        null);
                }
            }
            else
            {
                var assignments = activeAssignmentsBySection
                    .GetValueOrDefault(section.ClassSectionId, []);
                foreach (var assignment in assignments)
                {
                    if (!activeCurriculumByGradeSubject.TryGetValue(
                            assignment.GradeSubjectId,
                            out var matchingSubjects) ||
                        matchingSubjects.Length != 1 ||
                        matchingSubjects[0].GradeNumber != section.GradeNumber ||
                        matchingSubjects[0].SubjectId != assignment.SubjectId)
                    {
                        AddError(
                            TimetableInputBuildErrorCode.InvalidTeacherAssignment,
                            "تخصیص فعال استاد به مضمون فعال و هم‌درجه ارجاع نمی‌دهد.",
                            section.ClassSectionId,
                            assignment.TeacherId,
                            assignment.GradeSubjectId);
                    }
                }

                foreach (var subject in activeSubjects)
                {
                    var subjectAssignments = assignments
                        .Where(assignment =>
                            assignment.GradeSubjectId == subject.GradeSubjectId &&
                            assignment.SubjectId == subject.SubjectId)
                        .ToArray();
                    if (subjectAssignments.Length == 0)
                    {
                        AddError(
                            TimetableInputBuildErrorCode.MissingTeacherAssignment,
                            "برای مضمون فعال صنف TeacherAssignment فعال موجود نیست.",
                            section.ClassSectionId,
                            gradeSubjectId: subject.GradeSubjectId);
                        continue;
                    }

                    if (subjectAssignments.Length != 1)
                    {
                        AddError(
                            TimetableInputBuildErrorCode.DuplicateTeacherAssignment,
                            "برای مضمون فعال صنف بیش از یک TeacherAssignment فعال وجود دارد.",
                            section.ClassSectionId,
                            gradeSubjectId: subject.GradeSubjectId);
                        continue;
                    }

                    var assignment = subjectAssignments[0];
                    teachingAssignments.Add(new TimetableInputTeachingAssignment(
                        section.ClassSectionId,
                        section.GradeNumber,
                        subject.GradeSubjectId,
                        subject.SubjectId,
                        subject.SubjectCode,
                        subject.SubjectName,
                        subject.WeeklyHours,
                        assignment.TeacherId,
                        assignment.TeacherNumber,
                        assignment.TeacherName,
                        TimetableEntrySourceKind.TeacherAssignment,
                        assignment.TeacherAssignmentId,
                        null));
                }

                var supervisors = activeSupervisorsBySection
                    .GetValueOrDefault(section.ClassSectionId, []);
                if (supervisors.Length != 1)
                {
                    AddError(
                        TimetableInputBuildErrorCode.InvalidSupervisor,
                        "برای صنف ۴ تا ۱۲ دقیقاً یک سرپرست فعال لازم است.",
                        section.ClassSectionId);
                    continue;
                }

                var supervisor = supervisors[0];
                var supervisorAssignments = assignments.Where(
                    assignment =>
                        assignment.TeacherAssignmentId ==
                        supervisor.TeacherAssignmentId &&
                        assignment.TeacherId == supervisor.TeacherId)
                    .ToArray();
                var supervisorTeachingAssignments = teachingAssignments
                    .Where(assignment =>
                        assignment.ClassSectionId == section.ClassSectionId &&
                        assignment.TeacherAssignmentId ==
                        supervisor.TeacherAssignmentId)
                    .ToArray();
                if (supervisorAssignments.Length != 1 ||
                    supervisorTeachingAssignments.Length != 1)
                {
                    AddError(
                        TimetableInputBuildErrorCode.InvalidSupervisor,
                        "سرپرست باید به TeacherAssignment فعال و نصاب همان صنف ارجاع دهد.",
                        section.ClassSectionId,
                        supervisor.TeacherId);
                    continue;
                }

                var supervisorTeachingAssignment =
                    supervisorTeachingAssignments[0];
                if (supervisorTeachingAssignment.WeeklySessions <
                    SchoolDayCount)
                {
                    AddError(
                        TimetableInputBuildErrorCode.SupervisorSubjectDemandInsufficient,
                        "مضمون تخصیص‌یافته به سرپرست برای شش جلسه اول هفته نصاب کافی ندارد.",
                        section.ClassSectionId,
                        supervisor.TeacherId,
                        supervisorTeachingAssignment.GradeSubjectId);
                }

                if (firstPeriod is not null)
                {
                    AddSupervisorFirstPeriods(
                        section,
                        shift,
                        firstPeriod,
                        supervisor.TeacherId,
                        TimetableEntrySourceKind.TeacherAssignment,
                        supervisor.TeacherAssignmentId,
                        null,
                        supervisorTeachingAssignment.GradeSubjectId);
                }
            }
        }

        if (snapshot.Sections.Count == 0)
        {
            AddError(
                TimetableInputBuildErrorCode.MissingSection,
                "Snapshot فاقد صنف برای تولید تقسیم اوقات است.");
        }

        foreach (var error in _snapshotValidator.Validate(snapshot).Errors)
        {
            errors.Add(new TimetableInputBuildError(
                TimetableInputBuildErrorCode.InvalidSnapshot,
                error));
        }

        foreach (var assignment in teachingAssignments)
        {
            if (capacitiesByTeacher.TryGetValue(
                    assignment.TeacherId,
                    out var capacity) &&
                (!StringComparer.Ordinal.Equals(
                     assignment.TeacherNumber,
                     capacity.TeacherNumber) ||
                 !StringComparer.Ordinal.Equals(
                     assignment.TeacherName,
                     capacity.TeacherName)))
            {
                AddError(
                    TimetableInputBuildErrorCode.InvalidTeacherAssignment,
                    "هویت استاد در تخصیص با رکورد ظرفیت Snapshot تطابق ندارد.",
                    assignment.ClassSectionId,
                    assignment.TeacherId,
                    assignment.GradeSubjectId);
            }
        }

        var assignedSessionsByTeacher = teachingAssignments
            .GroupBy(assignment => assignment.TeacherId)
            .ToDictionary(
                group => group.Key,
                group => group.Sum(assignment =>
                    (long)assignment.WeeklySessions));
        var teachers = new List<TimetableInputTeacher>();
        foreach (var teacherId in assignedSessionsByTeacher.Keys.Order())
        {
            var assignedSessions = assignedSessionsByTeacher[teacherId];
            if (!capacitiesByTeacher.TryGetValue(teacherId, out var capacity))
            {
                AddError(
                    TimetableInputBuildErrorCode.MissingTeacherCapacity,
                    "برای استاد دارای تخصیص فعال ظرفیت هفتگی ثبت نشده است.",
                    teacherId: teacherId);
                continue;
            }

            if (capacity.WeeklyTeachingHours is < 3 or > 36)
            {
                AddError(
                    TimetableInputBuildErrorCode.InvalidTeacherCapacity,
                    "ظرفیت هفتگی استاد باید بین ۳ تا ۳۶ جلسه باشد.",
                    teacherId: teacherId);
                continue;
            }

            if (assignedSessions > capacity.WeeklyTeachingHours)
            {
                AddError(
                    TimetableInputBuildErrorCode.TeacherCapacityExceeded,
                    $"تخصیص {assignedSessions} جلسه هفتگی از ظرفیت {capacity.WeeklyTeachingHours} بیشتر است.",
                    teacherId: teacherId);
                continue;
            }

            teachers.Add(new TimetableInputTeacher(
                teacherId,
                capacity.TeacherNumber,
                capacity.TeacherName,
                capacity.WeeklyTeachingHours,
                (int)assignedSessions,
                capacity.WeeklyTeachingHours - (int)assignedSessions));
        }

        if (errors.Count > 0)
        {
            return new TimetableInputBuildResult(
                null,
                OrderErrors(errors));
        }

        var input = new TimetableInput(
            snapshot,
            sections.OrderBy(section => section.ClassSectionId),
            shifts.Values
                .OrderBy(shift => shift.SortOrder)
                .ThenBy(shift => shift.NormalizedName, StringComparer.Ordinal)
                .ThenBy(shift => shift.TimetableShiftId),
            periods.Values
                .OrderBy(period => period.TimetableShiftId)
                .ThenBy(period => period.PeriodNumber)
                .ThenBy(period => period.TimetablePeriodId),
            breaks.Values
                .OrderBy(breakTime => breakTime.TimetableShiftId)
                .ThenBy(breakTime => breakTime.StartTime)
                .ThenBy(breakTime => breakTime.TimetableBreakId),
            teachingAssignments
                .OrderBy(assignment => assignment.ClassSectionId)
                .ThenBy(assignment => assignment.GradeSubjectId)
                .ThenBy(assignment => assignment.TeacherId)
                .ThenBy(assignment => assignment.TeacherAssignmentId)
                .ThenBy(assignment =>
                    assignment.PrimaryClassroomAssignmentGroupId),
            teachers.OrderBy(teacher => teacher.TeacherId),
            supervisorFirstPeriods
                .OrderBy(requirement => requirement.ClassSectionId)
                .ThenBy(requirement => requirement.SchoolDay));
        return new TimetableInputBuildResult(input, []);

        void AddSupervisorFirstPeriods(
            TimetableSnapshotSection section,
            TimetableSnapshotShift shift,
            TimetableSnapshotPeriod firstPeriod,
            Guid teacherId,
            TimetableEntrySourceKind sourceKind,
            Guid? teacherAssignmentId,
            Guid? primaryGroupId,
            Guid? gradeSubjectId)
        {
            foreach (var schoolDay in Enum.GetValues<TimetableSchoolDay>())
            {
                supervisorFirstPeriods.Add(
                    new TimetableInputSupervisorFirstPeriod(
                        section.ClassSectionId,
                        schoolDay,
                        shift.TimetableShiftId,
                        firstPeriod.TimetablePeriodId,
                        FirstPeriodNumber,
                        teacherId,
                        sourceKind,
                        teacherAssignmentId,
                        primaryGroupId,
                        gradeSubjectId));
            }
        }

        void AddError(
            TimetableInputBuildErrorCode code,
            string message,
            Guid? classSectionId = null,
            Guid? teacherId = null,
            Guid? gradeSubjectId = null)
        {
            errors.Add(new TimetableInputBuildError(
                code,
                message,
                classSectionId,
                teacherId,
                gradeSubjectId));
        }
    }

    private static (int SessionsPerDay, int SessionsPerWeek) GetSessionCounts(
        int gradeNumber)
    {
        var sessionsPerDay = gradeNumber switch
        {
            <= 3 => 4,
            <= 6 => 5,
            _ => 6
        };
        return (sessionsPerDay, sessionsPerDay * SchoolDayCount);
    }

    private static IReadOnlyList<TimetableInputBuildError> OrderErrors(
        IEnumerable<TimetableInputBuildError> errors) =>
        Array.AsReadOnly(errors
            .OrderBy(error => error.Code)
            .ThenBy(error => error.ClassSectionId)
            .ThenBy(error => error.TeacherId)
            .ThenBy(error => error.GradeSubjectId)
            .ThenBy(error => error.Message, StringComparer.Ordinal)
            .ToArray());
}
