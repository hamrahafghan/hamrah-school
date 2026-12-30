using HamrahSchool.Core.Entities;
using HamrahSchool.Core.Enums;
using HamrahSchool.Core.ValueObjects;

namespace HamrahSchool.Core.Services;

public sealed class TimetableReadinessValidator
{
    private readonly TimetableSnapshotValidator _snapshotValidator;

    public TimetableReadinessValidator(
        TimetableSnapshotValidator? snapshotValidator = null)
    {
        _snapshotValidator =
            snapshotValidator ?? new TimetableSnapshotValidator();
    }

    public TimetableReadinessReport Validate(
        TimetableSnapshot snapshot,
        AcademicYearStatus academicYearStatus,
        DateTime? checkedAtUtc = null)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        var issues = new List<TimetableReadinessIssue>();

        if (academicYearStatus != AcademicYearStatus.Active)
        {
            issues.Add(CreateIssue(
                snapshot,
                TimetableReadinessIssueCode.InvalidAcademicYearStatus,
                "سال تعلیمی فعال نیست",
                "عملیات Timetable فقط برای سال تعلیمی فعال مجاز است.",
                "سال تعلیمی باید Active باشد."));
        }

        if (!snapshot.Settings.IsActive)
        {
            issues.Add(CreateIssue(
                snapshot,
                TimetableReadinessIssueCode.MissingTimetableSettings,
                "تنظیمات فعال موجود نیست",
                "Snapshot فاقد تنظیمات فعال Timetable است.",
                "تنظیمات Timetable مکتب را فعال کنید."));
        }

        if (!snapshot.Shifts.Any(shift => shift.IsActive))
        {
            issues.Add(CreateIssue(
                snapshot,
                TimetableReadinessIssueCode.MissingShift,
                "شیفت فعال موجود نیست",
                "برای تولید تقسیم اوقات حداقل یک شیفت فعال لازم است.",
                "یک شیفت معتبر و فعال تعریف کنید."));
        }

        if (!snapshot.SectionShifts.Any(assignment => assignment.IsActive))
        {
            issues.Add(CreateIssue(
                snapshot,
                TimetableReadinessIssueCode.MissingShiftAssignment,
                "تخصیص شیفت صنف موجود نیست",
                "هیچ تخصیص فعال شیفت برای صنف‌های سال تعلیمی ثبت نشده است.",
                "برای هر صنف دقیقاً یک شیفت فعال تعیین کنید."));
        }

        if (!snapshot.CurriculumSubjects.Any(subject => subject.IsActive))
        {
            issues.Add(CreateIssue(
                snapshot,
                TimetableReadinessIssueCode.GradeSubjectHoursNotSatisfied,
                "نصاب فعال موجود نیست",
                "هیچ مضمون فعال از نصاب در Snapshot موجود نیست.",
                "نصاب تأییدشده و مضامین فعال را بررسی کنید."));
        }

        foreach (var section in snapshot.Sections)
        {
            if (section.CurriculumPlanId is null)
            {
                issues.Add(CreateIssue(
                    snapshot,
                    TimetableReadinessIssueCode.MissingCurriculumPlan,
                    "نصاب صنف مشخص نیست",
                    "برای این صنف Plan صریح و معتبر تعیین نشده است.",
                    "Plan متعلق به همین مکتب و سال تعلیمی را تعیین کنید.",
                    classSectionId: section.ClassSectionId));
            }

            var activeShiftCount = snapshot.SectionShifts.Count(assignment =>
                assignment.IsActive &&
                assignment.ClassSectionId == section.ClassSectionId);
            if (activeShiftCount == 0)
            {
                issues.Add(CreateIssue(
                    snapshot,
                    TimetableReadinessIssueCode.MissingShiftAssignment,
                    "تخصیص شیفت صنف موجود نیست",
                    "برای این صنف تخصیص فعال شیفت ثبت نشده است.",
                    "برای صنف دقیقاً یک شیفت فعال تعیین کنید.",
                    classSectionId: section.ClassSectionId));
            }
            else if (activeShiftCount > 1)
            {
                issues.Add(CreateIssue(
                    snapshot,
                    TimetableReadinessIssueCode.DuplicateShiftAssignment,
                    "تخصیص شیفت صنف تکراری است",
                    "برای این صنف بیش از یک تخصیص فعال شیفت ثبت شده است.",
                    "تخصیص‌های فعال اضافی را غیرفعال کنید.",
                    classSectionId: section.ClassSectionId));
            }

            var primaryAssignmentCount = snapshot.PrimaryAssignments.Count(
                assignment =>
                    assignment.IsActive &&
                    assignment.ClassSectionId == section.ClassSectionId);
            if (section.GradeNumber is >= 1 and <= 3 &&
                primaryAssignmentCount == 0)
            {
                issues.Add(CreateIssue(
                    snapshot,
                    TimetableReadinessIssueCode.MissingPrimaryClassroomAssignment,
                    "تخصیص صنف ابتدایی معتبر نیست",
                    "برای این صنف ابتدایی دقیقاً یک گروه تخصیص فعال لازم است.",
                    "گروه تخصیص صنف ابتدایی را تعیین یا اصلاح کنید.",
                    classSectionId: section.ClassSectionId));
            }
            else if (section.GradeNumber is >= 1 and <= 3 &&
                     primaryAssignmentCount > 1)
            {
                issues.Add(CreateIssue(
                    snapshot,
                    TimetableReadinessIssueCode.InvalidPrimaryGradeSource,
                    "تخصیص صنف ابتدایی تکراری است",
                    "برای این صنف بیش از یک گروه تخصیص فعال ثبت شده است.",
                    "گروه‌های تخصیص اضافی را غیرفعال کنید.",
                    classSectionId: section.ClassSectionId));
            }

            if (section.GradeNumber is >= 4 and <= 12)
            {
                var supervisorCount = snapshot.Supervisors.Count(supervisor =>
                    supervisor.IsActive &&
                    supervisor.ClassSectionId == section.ClassSectionId);
                if (supervisorCount == 0)
                {
                    issues.Add(CreateIssue(
                        snapshot,
                        TimetableReadinessIssueCode.MissingSupervisor,
                        "سرپرست صنف موجود نیست",
                        "برای این صنف دقیقاً یک سرپرست فعال لازم است.",
                        "سرپرست را از TeacherAssignment معتبر تعیین کنید.",
                        classSectionId: section.ClassSectionId));
                }
                else if (supervisorCount > 1)
                {
                    issues.Add(CreateIssue(
                        snapshot,
                        TimetableReadinessIssueCode.DuplicateSupervisor,
                        "سرپرست صنف تکراری است",
                        "برای این صنف بیش از یک سرپرست فعال ثبت شده است.",
                        "سرپرست‌های اضافی را غیرفعال کنید.",
                        classSectionId: section.ClassSectionId));
                }
            }
        }

        var capacityTeacherIds = snapshot.TeacherCapacities
            .Select(capacity => capacity.TeacherId)
            .ToHashSet();
        var assignedTeacherIds = snapshot.TeacherAssignments
            .Where(assignment => assignment.IsActive)
            .Select(assignment => assignment.TeacherId)
            .Concat(snapshot.PrimaryAssignments
                .Where(assignment => assignment.IsActive)
                .Select(assignment => assignment.TeacherId))
            .Distinct();

        foreach (var teacherId in assignedTeacherIds.Where(
                     teacherId => !capacityTeacherIds.Contains(teacherId)))
        {
            issues.Add(new TimetableReadinessIssue(
                TimetableReadinessIssueCode.MissingTeacherCapacity,
                TimetableReadinessSeverity.Error,
                "ظرفیت استاد ثبت نشده است",
                "برای استاد تخصیص‌یافته ظرفیت هفتگی معتبر ثبت نشده است.",
                snapshot.SchoolId,
                snapshot.AcademicYearId,
                teacherId: teacherId,
                suggestedResolution:
                    "SchoolPrincipal ظرفیت را بین ۳ تا ۳۶ جلسه در هفته تعیین کند."));
        }

        foreach (var error in _snapshotValidator.Validate(snapshot).Errors)
        {
            issues.Add(CreateIssue(
                snapshot,
                TimetableReadinessIssueCode.TimetableModelInvalid,
                "منابع تقسیم اوقات نامعتبر است",
                error,
                "منابع و روابط ثبت‌شده در Snapshot را اصلاح کنید."));
        }

        return new TimetableReadinessReport(
            snapshot.SchoolId,
            snapshot.AcademicYearId,
            issues,
            checkedAtUtc ?? DateTime.UtcNow);
    }

    private static TimetableReadinessIssue CreateIssue(
        TimetableSnapshot snapshot,
        TimetableReadinessIssueCode code,
        string title,
        string description,
        string resolution,
        Guid? classSectionId = null)
    {
        return new TimetableReadinessIssue(
            code,
            TimetableReadinessSeverity.Error,
            title,
            description,
            snapshot.SchoolId,
            snapshot.AcademicYearId,
            classSectionId: classSectionId,
            suggestedResolution: resolution);
    }
}
