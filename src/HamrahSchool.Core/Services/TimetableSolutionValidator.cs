using HamrahSchool.Core.Entities;
using HamrahSchool.Core.Enums;
using HamrahSchool.Core.ValueObjects;

namespace HamrahSchool.Core.Services;

public sealed class TimetableSolutionValidator
{
    private readonly TimetableSnapshotValidator _snapshotValidator;

    public TimetableSolutionValidator(
        TimetableSnapshotValidator? snapshotValidator = null)
    {
        _snapshotValidator =
            snapshotValidator ?? new TimetableSnapshotValidator();
    }

    public TimetableSolutionValidationResult ValidateProposal(
        TimetableSnapshot snapshot,
        TimetableProposal proposal)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(proposal);

        var errors = new List<string>();
        if (!StringComparer.Ordinal.Equals(
                proposal.SourceFingerprint,
                snapshot.SourceFingerprint))
        {
            errors.Add("Fingerprint پیشنهاد با Snapshot تطابق ندارد.");
        }

        var proposalVersionId = Guid.NewGuid();
        var entries = proposal.Entries
            .Select(draft => new TimetableEntry(
                Guid.NewGuid(),
                proposalVersionId,
                snapshot.SchoolId,
                snapshot.AcademicYearId,
                draft,
                DateTime.UtcNow))
            .ToArray();

        errors.AddRange(ValidateEntries(
            snapshot,
            entries,
            proposalVersionId).Errors);
        return new TimetableSolutionValidationResult(errors);
    }

    public TimetableSolutionValidationResult ValidateEntries(
        TimetableSnapshot snapshot,
        IReadOnlyList<TimetableEntry> entries,
        Guid? expectedVersionId = null)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(entries);

        var errors = _snapshotValidator.Validate(snapshot).Errors.ToList();
        var items = entries.ToArray();

        if (items.Length == 0)
            errors.Add("نسخه باید حداقل یک ردیف درسی داشته باشد.");
        if (items.Any(entry => entry is null))
        {
            errors.Add("مجموعه Entries نمی‌تواند مقدار خالی داشته باشد.");
            return new TimetableSolutionValidationResult(errors);
        }

        var activeSectionShifts = snapshot.SectionShifts
            .Where(assignment => assignment.IsActive)
            .GroupBy(assignment => assignment.ClassSectionId)
            .ToDictionary(group => group.Key, group => group.ToArray());
        var shiftsById = snapshot.Shifts
            .GroupBy(shift => shift.TimetableShiftId)
            .ToDictionary(group => group.Key, group => group.First());
        var periodsById = snapshot.Shifts
            .SelectMany(shift => shift.Periods)
            .GroupBy(period => period.TimetablePeriodId)
            .ToDictionary(group => group.Key, group => group.First());
        var curriculumById = snapshot.CurriculumSubjects
            .GroupBy(subject => subject.GradeSubjectId)
            .ToDictionary(group => group.Key, group => group.First());
        var capacitiesByTeacher = snapshot.TeacherCapacities
            .GroupBy(capacity => capacity.TeacherId)
            .ToDictionary(group => group.Key, group => group.First());

        var sectionSlotKeys = new HashSet<(Guid, TimetableSchoolDay, int)>();

        foreach (var entry in items)
        {
            if (entry.SchoolId != snapshot.SchoolId ||
                entry.AcademicYearId != snapshot.AcademicYearId)
            {
                errors.Add("Entry متعلق به مکتب یا سال Snapshot نیست.");
            }
            if (expectedVersionId.HasValue &&
                entry.TimetableVersionId != expectedVersionId.Value)
            {
                errors.Add("Entry متعلق به Version مورد اعتبارسنجی نیست.");
            }
            if (!Enum.IsDefined(entry.SchoolDay))
                errors.Add("Entry دارای روز مکتب نامعتبر است.");

            if (!activeSectionShifts.TryGetValue(
                    entry.ClassSectionId,
                    out var sectionAssignments) ||
                sectionAssignments.Length != 1)
            {
                errors.Add("Entry به تخصیص فعال یکتای شیفت صنف ارجاع نمی‌دهد.");
                continue;
            }

            var section = sectionAssignments[0];
            if (entry.ClassSectionShiftAssignmentId !=
                    section.ClassSectionShiftAssignmentId ||
                entry.TimetableShiftId != section.TimetableShiftId)
            {
                errors.Add("Entry با تخصیص فعال شیفت صنف تطابق ندارد.");
            }

            if (!shiftsById.TryGetValue(
                    entry.TimetableShiftId,
                    out var shift) ||
                !shift.IsActive)
            {
                errors.Add("Entry به شیفت فعال Snapshot ارجاع نمی‌دهد.");
            }

            if (!periodsById.TryGetValue(
                    entry.TimetablePeriodId,
                    out var period) ||
                !period.IsActive ||
                period.TimetableShiftId != entry.TimetableShiftId ||
                period.PeriodNumber != entry.PeriodNumber ||
                period.StartTime != entry.StartTime ||
                period.EndTime != entry.EndTime)
            {
                errors.Add("Entry با دوره فعال Snapshot تطابق ندارد.");
            }

            if (snapshot.Breaks.Any(breakTime =>
                    breakTime.IsActive &&
                    breakTime.TimetableShiftId == entry.TimetableShiftId &&
                    entry.Overlaps(
                        breakTime.StartTime,
                        breakTime.EndTime)))
            {
                errors.Add("Entry با وقفه فعال هم‌پوشانی دارد.");
            }

            if (!curriculumById.TryGetValue(
                    entry.GradeSubjectId,
                    out var subject) ||
                !subject.IsActive ||
                subject.SubjectId != entry.SubjectId ||
                subject.GradeNumber != section.GradeNumber)
            {
                errors.Add("Entry با GradeSubject فعال صنف تطابق ندارد.");
            }

            ValidateSource(
                snapshot,
                entry,
                section.GradeNumber,
                errors);

            if (!capacitiesByTeacher.ContainsKey(entry.TeacherId))
                errors.Add("برای استاد Entry ظرفیت ثبت نشده است.");

            if (!sectionSlotKeys.Add((
                    entry.ClassSectionId,
                    entry.SchoolDay,
                    entry.PeriodNumber)))
            {
                errors.Add("صنف در یک روز و شماره دوره ردیف تکراری دارد.");
            }
        }

        ValidateTimeConflicts(items, errors);
        ValidateTeacherCapacity(items, capacitiesByTeacher, errors);
        ValidateSectionTotals(
            snapshot,
            items,
            activeSectionShifts,
            errors);
        ValidateSupervisors(snapshot, items, activeSectionShifts, errors);

        return new TimetableSolutionValidationResult(errors);
    }

    private static void ValidateSource(
        TimetableSnapshot snapshot,
        TimetableEntry entry,
        int gradeNumber,
        ICollection<string> errors)
    {
        if (gradeNumber is >= 1 and <= 3)
        {
            var assignments = snapshot.PrimaryAssignments.Where(item =>
                item.IsActive &&
                item.PrimaryClassroomAssignmentGroupId ==
                    entry.PrimaryClassroomAssignmentGroupId &&
                item.ClassSectionId == entry.ClassSectionId &&
                item.AcademicYearId == snapshot.AcademicYearId &&
                item.TeacherId == entry.TeacherId).ToArray();

            if (entry.SourceKind !=
                    TimetableEntrySourceKind.PrimaryClassroomAssignment ||
                assignments.Length != 1 ||
                entry.TeacherAssignmentId.HasValue)
            {
                errors.Add(
                    "صنف‌های ۱ تا ۳ باید از گروه فعال صنف ابتدایی استفاده کنند.");
            }
        }
        else
        {
            var assignments = snapshot.TeacherAssignments.Where(item =>
                item.IsActive &&
                item.TeacherAssignmentId == entry.TeacherAssignmentId &&
                item.AcademicYearId == snapshot.AcademicYearId &&
                item.ClassSectionId == entry.ClassSectionId &&
                item.GradeSubjectId == entry.GradeSubjectId &&
                item.SubjectId == entry.SubjectId &&
                item.TeacherId == entry.TeacherId).ToArray();

            if (entry.SourceKind != TimetableEntrySourceKind.TeacherAssignment ||
                assignments.Length != 1 ||
                entry.PrimaryClassroomAssignmentGroupId.HasValue)
            {
                errors.Add(
                    "صنف‌های ۴ تا ۱۲ باید از TeacherAssignment فعال استفاده کنند.");
            }
        }
    }

    private static void ValidateTimeConflicts(
        IReadOnlyList<TimetableEntry> entries,
        ICollection<string> errors)
    {
        for (var leftIndex = 0; leftIndex < entries.Count; leftIndex++)
        {
            for (var rightIndex = leftIndex + 1;
                 rightIndex < entries.Count;
                 rightIndex++)
            {
                var left = entries[leftIndex];
                var right = entries[rightIndex];
                if (left.SchoolDay != right.SchoolDay ||
                    !left.Overlaps(right.StartTime, right.EndTime))
                {
                    continue;
                }

                if (left.ClassSectionId == right.ClassSectionId)
                    errors.Add("برنامه یک صنف در ساعت واقعی هم‌پوشانی دارد.");
                if (left.TeacherId == right.TeacherId)
                    errors.Add("برنامه یک استاد در شیفت‌ها هم‌پوشانی دارد.");
            }
        }
    }

    private static void ValidateTeacherCapacity(
        IEnumerable<TimetableEntry> entries,
        IReadOnlyDictionary<Guid, TimetableSnapshotTeacherCapacity> capacities,
        ICollection<string> errors)
    {
        foreach (var teacherEntries in entries.GroupBy(entry => entry.TeacherId))
        {
            if (!capacities.TryGetValue(
                    teacherEntries.Key,
                    out var capacity))
            {
                errors.Add("ظرفیت هفتگی استاد در Snapshot وجود ندارد.");
                continue;
            }

            if (capacity.WeeklyTeachingHours is < 3 or > 36)
                errors.Add("ظرفیت استاد باید بین ۳ تا ۳۶ جلسه باشد.");
            if (teacherEntries.Count() > capacity.WeeklyTeachingHours)
                errors.Add("مجموع جلسات استاد از ظرفیت مشترک هفتگی بیشتر است.");
        }
    }

    private static void ValidateSectionTotals(
        TimetableSnapshot snapshot,
        IReadOnlyList<TimetableEntry> entries,
        IReadOnlyDictionary<Guid, TimetableSnapshotClassSectionShift[]>
            activeSectionShifts,
        ICollection<string> errors)
    {
        foreach (var sectionGroup in activeSectionShifts)
        {
            if (sectionGroup.Value.Length != 1)
                continue;

            var section = sectionGroup.Value[0];
            var sectionEntries = entries
                .Where(entry => entry.ClassSectionId == sectionGroup.Key)
                .ToArray();
            var perDay = section.GradeNumber switch
            {
                >= 1 and <= 3 => 4,
                >= 4 and <= 6 => 5,
                >= 7 and <= 12 => 6,
                _ => 0
            };

            if (perDay == 0)
            {
                errors.Add("شماره صنف معتبر نیست.");
                continue;
            }

            if (sectionEntries.Length != perDay * 6)
                errors.Add("مجموع هفتگی ردیف‌های صنف دقیق نیست.");

            foreach (var day in Enum.GetValues<TimetableSchoolDay>())
            {
                if (sectionEntries.Count(entry => entry.SchoolDay == day) !=
                    perDay)
                {
                    errors.Add("تعداد ردیف روزانه صنف با باند صنفی تطابق ندارد.");
                }
            }

            var activeSubjects = snapshot.CurriculumSubjects
                .Where(subject =>
                    subject.IsActive &&
                    subject.GradeNumber == section.GradeNumber)
                .ToArray();
            if (activeSubjects.Length == 0)
                errors.Add("برای صنف نصاب فعال ثبت نشده است.");

            foreach (var subject in activeSubjects)
            {
                var actual = sectionEntries.Count(entry =>
                    entry.GradeSubjectId == subject.GradeSubjectId);
                if (actual != subject.WeeklyHours)
                {
                    errors.Add(
                        $"جلسات مضمون {subject.GradeSubjectId} با نصاب مصوب برابر نیست.");
                }
            }

            if (sectionEntries.Any(entry =>
                    !activeSubjects.Any(subject =>
                        subject.GradeSubjectId == entry.GradeSubjectId)))
            {
                errors.Add("Entry اضافی خارج از نصاب فعال صنف وجود دارد.");
            }
        }
    }

    private static void ValidateSupervisors(
        TimetableSnapshot snapshot,
        IReadOnlyList<TimetableEntry> entries,
        IReadOnlyDictionary<Guid, TimetableSnapshotClassSectionShift[]>
            activeSectionShifts,
        ICollection<string> errors)
    {
        foreach (var sectionGroup in activeSectionShifts)
        {
            if (sectionGroup.Value.Length != 1)
                continue;

            var section = sectionGroup.Value[0];
            var primaryGrade = section.GradeNumber is >= 1 and <= 3;
            var supervisors = snapshot.Supervisors
                .Where(item =>
                    item.IsActive &&
                    item.ClassSectionId == sectionGroup.Key)
                .ToArray();

            Guid? supervisorTeacherId;
            Guid? primaryGroupId = null;
            Guid? teacherAssignmentId = null;

            if (primaryGrade)
            {
                if (supervisors.Length != 0)
                {
                    errors.Add(
                        "صنف‌های ۱ تا ۳ نباید ClassSupervisorAssignment جداگانه داشته باشند.");
                }

                var primary = snapshot.PrimaryAssignments.FirstOrDefault(item =>
                    item.IsActive &&
                    item.ClassSectionId == sectionGroup.Key);
                supervisorTeacherId = primary?.TeacherId;
                primaryGroupId = primary?.PrimaryClassroomAssignmentGroupId;
            }
            else
            {
                if (supervisors.Length != 1)
                {
                    errors.Add(
                        "برای هر صنف ۴ تا ۱۲ دقیقاً یک سرپرست فعال لازم است.");
                    continue;
                }

                var supervisor = supervisors[0];
                supervisorTeacherId = supervisor.TeacherId;
                teacherAssignmentId = supervisor.TeacherAssignmentId;
            }

            foreach (var day in Enum.GetValues<TimetableSchoolDay>())
            {
                var firstPeriods = entries
                    .Where(entry =>
                        entry.ClassSectionId == sectionGroup.Key &&
                        entry.SchoolDay == day &&
                        entry.PeriodNumber == 1)
                    .ToArray();

                if (firstPeriods.Length != 1 ||
                    supervisorTeacherId is null)
                {
                    errors.Add(
                        "باید در دوره اول هر یک از شش روز یک سرپرست تدریس کند.");
                    continue;
                }

                var entry = firstPeriods[0];
                var sourceMatches = primaryGrade
                    ? entry.SourceKind ==
                          TimetableEntrySourceKind.PrimaryClassroomAssignment &&
                      entry.PrimaryClassroomAssignmentGroupId == primaryGroupId
                    : entry.SourceKind ==
                          TimetableEntrySourceKind.TeacherAssignment &&
                      entry.TeacherAssignmentId == teacherAssignmentId;

                if (entry.TeacherId != supervisorTeacherId ||
                    !sourceMatches ||
                    !entry.IsSupervisorEntry)
                {
                    errors.Add(
                        "دوره اول باید به‌عنوان جلسه سرپرست مؤثر ثبت شود.");
                }
            }

            foreach (var flaggedEntry in entries.Where(entry =>
                         entry.ClassSectionId == sectionGroup.Key &&
                         entry.IsSupervisorEntry))
            {
                if (flaggedEntry.PeriodNumber != 1 ||
                    flaggedEntry.TeacherId != supervisorTeacherId)
                {
                    errors.Add(
                        "پرچم جلسه سرپرست فقط برای استاد سرپرست در دوره اول معتبر است.");
                }
            }
        }
    }
}
