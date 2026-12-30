namespace HamrahSchool.Core.ValueObjects;

public sealed record CurriculumPlanGradeSubject(
    Guid Id,
    Guid CurriculumPlanId,
    Guid SubjectId,
    string SubjectCode,
    string SubjectName,
    int GradeNumber,
    int WeeklyHours,
    bool IsActive);
