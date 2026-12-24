namespace HamrahSchool.API.Contracts.Subjects;

public sealed record GradeCurriculumSummaryResponse(
    int GradeNumber,
    int ActiveSubjectCount,
    int InactiveSubjectCount,
    int TotalWeeklyHours,
    int? ExpectedWeeklyHours,
    bool IsValid,
    string? Warning
);
