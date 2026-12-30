namespace HamrahSchool.Core.ValueObjects;

public sealed class TimetableSubjectDistributionResult
{
    public Guid ClassSectionId { get; }
    public Guid SubjectId { get; }
    public int SessionCount { get; }
    public int ActiveDayCount { get; }
    public int ConsecutiveSessionCount { get; }

    public bool IsSpreadAcrossDifferentDays =>
        ActiveDayCount >= 2;

    public bool IsSoftPreference => true;

    public TimetableSubjectDistributionResult(
        Guid classSectionId,
        Guid subjectId,
        int sessionCount,
        int activeDayCount,
        int consecutiveSessionCount)
    {
        if (classSectionId == Guid.Empty)
            throw new ArgumentException(
                "شناسه بخش صنفی معتبر نیست.");

        if (subjectId == Guid.Empty)
            throw new ArgumentException(
                "شناسه مضمون معتبر نیست.");

        if (sessionCount < 0 ||
            activeDayCount < 0 ||
            consecutiveSessionCount < 0)
        {
            throw new ArgumentOutOfRangeException(
                "تعداد نشست‌ها یا روزهای فعال معتبر نیست.");
        }

        ClassSectionId = classSectionId;
        SubjectId = subjectId;
        SessionCount = sessionCount;
        ActiveDayCount = activeDayCount;
        ConsecutiveSessionCount = consecutiveSessionCount;
    }
}

public sealed class TimetableGenerationQualityResult
{
    public IReadOnlyList<TimetableSubjectDistributionResult>
        SubjectDistribution { get; }

    public bool IsSoftPreference => true;

    public bool ConsecutiveSessionsAllowed => true;

    public TimetableGenerationQualityResult(
        IReadOnlyList<TimetableSubjectDistributionResult>
            subjectDistribution)
    {
        if (subjectDistribution is null)
            throw new ArgumentNullException(
                nameof(subjectDistribution));

        SubjectDistribution =
            Array.AsReadOnly(subjectDistribution.ToArray());
    }
}
