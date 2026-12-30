using HamrahSchool.Core.Enums;

namespace HamrahSchool.Core.Entities;

public sealed class TimetableReadinessReport
{
    public Guid SchoolId { get; }
    public Guid AcademicYearId { get; }
    public DateTime CheckedAtUtc { get; }
    public bool IsReady { get; }
    public int ErrorCount { get; }
    public int WarningCount { get; }
    public int InformationCount { get; }
    public IReadOnlyList<TimetableReadinessIssue> Issues { get; }

    public TimetableReadinessReport(
        Guid schoolId,
        Guid academicYearId,
        IReadOnlyList<TimetableReadinessIssue> issues)
        : this(
            schoolId,
            academicYearId,
            issues,
            DateTime.UtcNow)
    {
    }

    public TimetableReadinessReport(
        Guid schoolId,
        Guid academicYearId,
        IReadOnlyList<TimetableReadinessIssue> issues,
        DateTime checkedAtUtc)
    {
        if (schoolId == Guid.Empty)
            throw new ArgumentException("شناسه مکتب الزامی است.");

        if (academicYearId == Guid.Empty)
            throw new ArgumentException("شناسه سال تعلیمی الزامی است.");

        if (issues is null)
            throw new ArgumentNullException(nameof(issues));

        var copiedIssues = issues.ToArray();

        foreach (var issue in copiedIssues)
        {
            if (issue is null)
            {
                throw new ArgumentException(
                    "لیست موضوعات آماده‌سازی نمی‌تواند شامل مقدار خالی باشد.");
            }

            if (issue.SchoolId != schoolId)
                throw new ArgumentException(
                    "موضوع آماده‌سازی متعلق به مکتب دیگری است.");

            if (issue.AcademicYearId != academicYearId)
                throw new ArgumentException(
                    "موضوع آماده‌سازی متعلق به سال تعلیمی دیگری است.");
        }

        SchoolId = schoolId;
        AcademicYearId = academicYearId;
        CheckedAtUtc = NormalizeUtcTimestamp(checkedAtUtc);

        ErrorCount = copiedIssues.Count(
            issue => issue.Severity ==
                     TimetableReadinessSeverity.Error);

        WarningCount = copiedIssues.Count(
            issue => issue.Severity ==
                     TimetableReadinessSeverity.Warning);

        InformationCount = copiedIssues.Count(
            issue => issue.Severity ==
                     TimetableReadinessSeverity.Information);

        IsReady = ErrorCount == 0;
        Issues = Array.AsReadOnly(copiedIssues);
    }

    public bool IsReadyForGeneration()
    {
        return IsReady;
    }

    public bool IsReadyForPublication()
    {
        return IsReady;
    }

    public IReadOnlyList<TimetableReadinessIssue> GetErrors()
    {
        return Issues
            .Where(issue =>
                issue.Severity ==
                TimetableReadinessSeverity.Error)
            .ToArray();
    }

    public IReadOnlyList<TimetableReadinessIssue> GetWarnings()
    {
        return Issues
            .Where(issue =>
                issue.Severity ==
                TimetableReadinessSeverity.Warning)
            .ToArray();
    }

    public IReadOnlyList<TimetableReadinessIssue> GetInformation()
    {
        return Issues
            .Where(issue =>
                issue.Severity ==
                TimetableReadinessSeverity.Information)
            .ToArray();
    }

    private static DateTime NormalizeUtcTimestamp(DateTime value)
    {
        if (value.Kind == DateTimeKind.Unspecified)
            throw new ArgumentException(
                "زمان بررسی آماده‌سازی باید UTC یا زمان مشخص‌شده باشد.");

        return DateTime.SpecifyKind(
            value.Kind == DateTimeKind.Local
                ? value.ToUniversalTime()
                : value,
            DateTimeKind.Utc);
    }
}
