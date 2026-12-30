using HamrahSchool.Core.Enums;

namespace HamrahSchool.Core.Entities;

public sealed class TimetableReadinessIssue
{
    public TimetableReadinessIssueCode Code { get; }
    public TimetableReadinessSeverity Severity { get; }
    public string Title { get; }
    public string Description { get; }
    public Guid SchoolId { get; }
    public Guid AcademicYearId { get; }
    public Guid? ClassSectionId { get; }
    public Guid? SubjectId { get; }
    public Guid? TeacherId { get; }
    public string? SuggestedResolution { get; }
    public DateTime DetectedAtUtc { get; }

    public TimetableReadinessIssue(
        TimetableReadinessIssueCode code,
        TimetableReadinessSeverity severity,
        string title,
        string description,
        Guid schoolId,
        Guid academicYearId,
        Guid? classSectionId = null,
        Guid? subjectId = null,
        Guid? teacherId = null,
        string? suggestedResolution = null,
        DateTime? detectedAtUtc = null)
    {
        if (!Enum.IsDefined(code))
            throw new ArgumentException("کد موضوع آماده‌سازی معتبر نیست.");

        if (!Enum.IsDefined(severity))
            throw new ArgumentException("سطح موضوع آماده‌سازی معتبر نیست.");

        if (string.IsNullOrWhiteSpace(title))
            throw new ArgumentException("عنوان موضوع آماده‌سازی الزامی است.");

        if (title.Trim().Length > 150)
            throw new ArgumentException(
                "عنوان موضوع آماده‌سازی بیش از ۱۵۰ حرف نمی‌تواند باشد.");

        if (string.IsNullOrWhiteSpace(description))
            throw new ArgumentException("شرح موضوع آماده‌سازی الزامی است.");

        if (description.Trim().Length > 1000)
            throw new ArgumentException(
                "شرح موضوع آماده‌سازی بیش از ۱۰۰۰ حرف نمی‌تواند باشد.");

        if (schoolId == Guid.Empty)
            throw new ArgumentException("شناسه مکتب الزامی است.");

        if (academicYearId == Guid.Empty)
            throw new ArgumentException("شناسه سال تعلیمی الزامی است.");

        if (classSectionId.HasValue &&
            classSectionId.Value == Guid.Empty)
        {
            throw new ArgumentException("شناسه بخش صنفی معتبر نیست.");
        }

        if (subjectId.HasValue &&
            subjectId.Value == Guid.Empty)
        {
            throw new ArgumentException("شناسه مضمون معتبر نیست.");
        }

        if (teacherId.HasValue &&
            teacherId.Value == Guid.Empty)
        {
            throw new ArgumentException("شناسه استاد معتبر نیست.");
        }

        string? normalizedResolution = null;

        if (!string.IsNullOrWhiteSpace(suggestedResolution))
        {
            normalizedResolution = suggestedResolution.Trim();

            if (normalizedResolution.Length > 1000)
                throw new ArgumentException(
                    "راه‌حل پیشنهادی بیش از ۱۰۰۰ حرف نمی‌تواند باشد.");
        }

        Code = code;
        Severity = severity;
        Title = title.Trim();
        Description = description.Trim();
        SchoolId = schoolId;
        AcademicYearId = academicYearId;
        ClassSectionId = classSectionId;
        SubjectId = subjectId;
        TeacherId = teacherId;
        SuggestedResolution = normalizedResolution;
        DetectedAtUtc =
            NormalizeUtcTimestamp(detectedAtUtc ?? DateTime.UtcNow);
    }

    private static DateTime NormalizeUtcTimestamp(DateTime value)
    {
        if (value.Kind == DateTimeKind.Unspecified)
            throw new ArgumentException(
                "زمان تشخیص موضوع آماده‌سازی باید UTC یا زمان مشخص‌شده باشد.");

        return DateTime.SpecifyKind(
            value.Kind == DateTimeKind.Local
                ? value.ToUniversalTime()
                : value,
            DateTimeKind.Utc);
    }
}
