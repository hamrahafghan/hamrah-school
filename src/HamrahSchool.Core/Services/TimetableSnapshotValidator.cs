using HamrahSchool.Core.Enums;
using HamrahSchool.Core.ValueObjects;

namespace HamrahSchool.Core.Services;

public sealed class TimetableSnapshotValidator
{
    public TimetableValidationResult Validate(
        TimetableSnapshot snapshot,
        Guid? expectedSettingsId = null)
    {
        ArgumentNullException.ThrowIfNull(snapshot);

        var errors = new List<string>();
        var settings = snapshot.Settings;

        if (!settings.IsActive)
            errors.Add("تنظیمات Snapshot فعال نیست.");
        if (expectedSettingsId.HasValue &&
            snapshot.TimetableSettingsId != expectedSettingsId.Value)
        {
            errors.Add("شناسه تنظیمات Snapshot با نسخه تطابق ندارد.");
        }

        AddDuplicateErrors(
            snapshot.Sections,
            section => section.ClassSectionId,
            "شناسه صنف در Snapshot تکراری است.",
            errors);
        AddDuplicateErrors(
            snapshot.Shifts,
            shift => shift.TimetableShiftId,
            "شناسه شیفت در Snapshot تکراری است.",
            errors);
        AddDuplicateErrors(
            snapshot.Shifts,
            shift => (shift.SchoolId, shift.NormalizedName),
            "نام نرمال‌شده شیفت در محدوده مکتب تکراری است.",
            errors);

        var shiftById = snapshot.Shifts
            .GroupBy(shift => shift.TimetableShiftId)
            .ToDictionary(group => group.Key, group => group.First());
        var periodIds = new HashSet<Guid>();

        foreach (var shift in snapshot.Shifts)
        {
            if (shift.TimetableSettingsId != settings.TimetableSettingsId ||
                shift.SchoolId != snapshot.SchoolId)
            {
                errors.Add("شیفت Snapshot متعلق به تنظیمات یا مکتب دیگری است.");
            }

            if (shift.NormalizedName !=
                ShiftNameCanonicalizerV1.Normalize(shift.Name))
            {
                errors.Add("کلید نرمال‌شده شیفت معتبر نیست.");
            }

            var periods = shift.Periods;
            AddDuplicateErrors(
                periods,
                period => period.PeriodNumber,
                $"شماره دوره در شیفت {shift.TimetableShiftId} تکراری است.",
                errors);

            foreach (var period in periods)
            {
                if (!periodIds.Add(period.TimetablePeriodId))
                    errors.Add("شناسه دوره در Snapshot تکراری است.");
                if (period.TimetableShiftId != shift.TimetableShiftId)
                    errors.Add("دوره Snapshot متعلق به شیفت دیگری است.");
            }

            for (var left = 0; left < periods.Count; left++)
            {
                if (!periods[left].IsActive)
                    continue;

                for (var right = left + 1; right < periods.Count; right++)
                {
                    if (periods[right].IsActive &&
                        periods[left].StartTime < periods[right].EndTime &&
                        periods[right].StartTime < periods[left].EndTime)
                    {
                        errors.Add("دوره‌های فعال یک شیفت هم‌پوشانی دارند.");
                    }
                }
            }
        }

        foreach (var breakTime in snapshot.Breaks)
        {
            if (!shiftById.TryGetValue(
                    breakTime.TimetableShiftId,
                    out var shift))
            {
                errors.Add("وقفه Snapshot به شیفت موجود ارجاع نمی‌دهد.");
                continue;
            }

            if (breakTime.IsActive &&
                shift.Periods.Any(period =>
                    period.IsActive &&
                    period.StartTime < breakTime.EndTime &&
                    breakTime.StartTime < period.EndTime))
            {
                errors.Add("وقفه فعال با دوره فعال هم‌پوشانی دارد.");
            }

            if (breakTime.AfterPeriodNumber.HasValue &&
                !shift.Periods.Any(period =>
                    period.PeriodNumber == breakTime.AfterPeriodNumber))
            {
                errors.Add("وقفه به شماره دوره موجود ارجاع نمی‌دهد.");
            }
        }

        AddDuplicateErrors(
            snapshot.CurriculumSubjects,
            subject => subject.GradeSubjectId,
            "GradeSubject در Snapshot تکراری است.",
            errors);
        AddDuplicateErrors(
            snapshot.Breaks,
            breakTime => breakTime.TimetableBreakId,
            "شناسه وقفه در Snapshot تکراری است.",
            errors);
        AddDuplicateErrors(
            snapshot.TeacherCapacities,
            capacity => capacity.TeacherId,
            "ظرفیت استاد در Snapshot تکراری است.",
            errors);
        AddDuplicateErrors(
            snapshot.TeacherAssignments,
            assignment => assignment.TeacherAssignmentId,
            "TeacherAssignment در Snapshot تکراری است.",
            errors);
        AddDuplicateErrors(
            snapshot.PrimaryAssignments,
            assignment => assignment.PrimaryClassroomAssignmentGroupId,
            "گروه تخصیص صنف ابتدایی در Snapshot تکراری است.",
            errors);
        AddDuplicateErrors(
            snapshot.PrimaryAssignments.Where(item => item.IsActive),
            assignment => assignment.ClassSectionId,
            "برای صنف ابتدایی بیش از یک گروه فعال وجود دارد.",
            errors);
        AddDuplicateErrors(
            snapshot.SectionShifts,
            assignment => assignment.ClassSectionShiftAssignmentId,
            "تخصیص شیفت صنف در Snapshot تکراری است.",
            errors);
        AddDuplicateErrors(
            snapshot.Supervisors.Where(item => item.IsActive),
            supervisor => supervisor.ClassSectionId,
            "برای صنف بیش از یک سرپرست فعال وجود دارد.",
            errors);

        var capacityByTeacher = snapshot.TeacherCapacities
            .GroupBy(capacity => capacity.TeacherId)
            .ToDictionary(group => group.Key, group => group.First());
        var curriculumById = snapshot.CurriculumSubjects
            .GroupBy(subject => subject.GradeSubjectId)
            .ToDictionary(group => group.Key, group => group.First());
        var sectionById = snapshot.Sections
            .GroupBy(section => section.ClassSectionId)
            .ToDictionary(group => group.Key, group => group.First());

        foreach (var section in snapshot.Sections)
        {
            if (section.SchoolId != snapshot.SchoolId ||
                section.AcademicYearId != snapshot.AcademicYearId)
            {
                errors.Add("صنف Snapshot متعلق به مکتب یا سال دیگری است.");
            }
            if (section.CurriculumPlanId is null)
                errors.Add("صنف Snapshot نصاب درسی مشخص ندارد.");
        }

        foreach (var capacity in snapshot.TeacherCapacities)
        {
            if (capacity.TeacherId == Guid.Empty ||
                capacity.WeeklyTeachingHours is < 3 or > 36)
            {
                errors.Add("ظرفیت استاد باید بین ۳ تا ۳۶ جلسه باشد.");
            }
        }

        foreach (var assignment in snapshot.TeacherAssignments)
        {
            if (assignment.SchoolId != snapshot.SchoolId)
                errors.Add("TeacherAssignment به مکتب دیگری تعلق دارد.");
            if (assignment.AcademicYearId != snapshot.AcademicYearId)
                errors.Add("TeacherAssignment به سال دیگری تعلق دارد.");
            if (!capacityByTeacher.ContainsKey(assignment.TeacherId))
                errors.Add("برای TeacherAssignment ظرفیت استاد ثبت نشده است.");
            if (!sectionById.TryGetValue(assignment.ClassSectionId, out var section))
            {
                errors.Add("TeacherAssignment به صنف موجود ارجاع نمی‌دهد.");
            }
            else if (section.GradeNumber is < 4 or > 12)
            {
                errors.Add("TeacherAssignment باید به صنف ۴ تا ۱۲ تعلق داشته باشد.");
            }

            if (!curriculumById.TryGetValue(
                    assignment.GradeSubjectId,
                    out var subject))
            {
                errors.Add("TeacherAssignment به GradeSubject موجود ارجاع نمی‌دهد.");
            }
            else if (subject.SubjectId != assignment.SubjectId ||
                     sectionById.TryGetValue(
                         assignment.ClassSectionId,
                         out var assignedSection) &&
                     (subject.GradeNumber != assignedSection.GradeNumber ||
                      subject.CurriculumPlanId != assignedSection.CurriculumPlanId))
            {
                errors.Add("TeacherAssignment با GradeSubject و نصاب صنف تطابق ندارد.");
            }
        }

        foreach (var assignment in snapshot.PrimaryAssignments)
        {
            if (assignment.SchoolId != snapshot.SchoolId)
                errors.Add("گروه ابتدایی به مکتب دیگری تعلق دارد.");
            if (assignment.AcademicYearId != snapshot.AcademicYearId)
                errors.Add("گروه ابتدایی به سال دیگری تعلق دارد.");
            if (!capacityByTeacher.ContainsKey(assignment.TeacherId))
                errors.Add("برای گروه ابتدایی ظرفیت استاد ثبت نشده است.");
            if (!sectionById.TryGetValue(
                    assignment.ClassSectionId,
                    out var section))
            {
                errors.Add("گروه ابتدایی به صنف موجود ارجاع نمی‌دهد.");
            }
            else if (section.GradeNumber is < 1 or > 3)
            {
                errors.Add("گروه ابتدایی باید به صنف ۱ تا ۳ تعلق داشته باشد.");
            }
        }

        foreach (var supervisor in snapshot.Supervisors)
        {
            if (supervisor.SchoolId != snapshot.SchoolId)
                errors.Add("سرپرست به مکتب دیگری تعلق دارد.");
            if (supervisor.AcademicYearId != snapshot.AcademicYearId)
                errors.Add("سرپرست به سال دیگری تعلق دارد.");
            if (!sectionById.TryGetValue(
                    supervisor.ClassSectionId,
                    out var section))
            {
                errors.Add("سرپرست به صنف Snapshot ارجاع نمی‌دهد.");
            }
            else if (section.GradeNumber is < 4 or > 12)
            {
                errors.Add(
                    "صنف‌های ۱ تا ۳ نباید رکورد سرپرست جداگانه داشته باشند.");
            }

            if (!snapshot.TeacherAssignments.Any(assignment =>
                    assignment.IsActive &&
                    assignment.TeacherAssignmentId ==
                    supervisor.TeacherAssignmentId &&
                    assignment.SchoolId == supervisor.SchoolId &&
                    assignment.AcademicYearId == supervisor.AcademicYearId &&
                    assignment.ClassSectionId == supervisor.ClassSectionId &&
                    assignment.TeacherId == supervisor.TeacherId))
            {
                errors.Add(
                    "سرپرست باید به TeacherAssignment فعال همان استاد ارجاع دهد.");
            }
        }

        AddDuplicateErrors(
            snapshot.SectionShifts.Where(assignment => assignment.IsActive),
            assignment => assignment.ClassSectionId,
            "برای یک صنف بیش از یک تخصیص شیفت فعال وجود دارد.",
            errors);

        foreach (var assignment in snapshot.SectionShifts)
        {
            if (assignment.SchoolId != snapshot.SchoolId)
                errors.Add("تخصیص شیفت به مکتب دیگری تعلق دارد.");
            if (assignment.AcademicYearId != snapshot.AcademicYearId)
                errors.Add("تخصیص شیفت به سال دیگری تعلق دارد.");

            if (!sectionById.TryGetValue(
                    assignment.ClassSectionId,
                    out var section))
            {
                errors.Add("تخصیص شیفت به صنف Snapshot ارجاع نمی‌دهد.");
            }
            else if (section.GradeNumber != assignment.GradeNumber)
            {
                errors.Add("درجه تخصیص شیفت با صنف Snapshot تطابق ندارد.");
            }

            if (!shiftById.TryGetValue(
                    assignment.TimetableShiftId,
                    out var shift))
            {
                errors.Add("تخصیص شیفت به شیفت Snapshot ارجاع نمی‌دهد.");
            }
            else if (assignment.ShiftName != shift.Name)
            {
                errors.Add("نام شیفت تخصیص با داده Snapshot تطابق ندارد.");
            }
        }

        foreach (var section in snapshot.Sections)
        {
            var activeSectionShifts = snapshot.SectionShifts.Count(assignment =>
                assignment.IsActive &&
                assignment.ClassSectionId == section.ClassSectionId);
            if (activeSectionShifts != 1)
                errors.Add("برای هر صنف دقیقاً یک تخصیص شیفت فعال لازم است.");

            if (section.GradeNumber is >= 1 and <= 3)
            {
                if (snapshot.PrimaryAssignments.Count(assignment =>
                        assignment.IsActive &&
                        assignment.ClassSectionId == section.ClassSectionId) != 1)
                {
                    errors.Add(
                        "برای هر صنف ۱ تا ۳ دقیقاً یک گروه ابتدایی فعال لازم است.");
                }

                if (snapshot.Supervisors.Any(supervisor =>
                        supervisor.ClassSectionId == section.ClassSectionId))
                {
                    errors.Add(
                        "صنف‌های ۱ تا ۳ نباید رکورد سرپرست جداگانه داشته باشند.");
                }
            }
            else if (snapshot.Supervisors.Count(supervisor =>
                         supervisor.IsActive &&
                         supervisor.ClassSectionId == section.ClassSectionId) != 1)
            {
                errors.Add(
                    "برای هر صنف ۴ تا ۱۲ دقیقاً یک سرپرست فعال لازم است.");
            }

            var sectionShift = snapshot.SectionShifts.FirstOrDefault(
                assignment =>
                    assignment.IsActive &&
                    assignment.ClassSectionId == section.ClassSectionId);
            if (sectionShift is not null &&
                (!shiftById.TryGetValue(
                     sectionShift.TimetableShiftId,
                     out var shift) ||
                 !shift.IsActive))
            {
                errors.Add("تخصیص فعال باید به شیفت فعال ارجاع دهد.");
            }
        }

        return new TimetableValidationResult(errors);
    }

    private static void AddDuplicateErrors<T, TKey>(
        IEnumerable<T> values,
        Func<T, TKey> keySelector,
        string message,
        ICollection<string> errors)
        where TKey : notnull
    {
        if (values.GroupBy(keySelector).Any(group => group.Count() > 1))
            errors.Add(message);
    }
}
