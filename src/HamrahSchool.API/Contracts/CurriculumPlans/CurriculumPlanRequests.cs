namespace HamrahSchool.API.Contracts.CurriculumPlans;

public sealed record CreateCurriculumPlanRequest(
    string Name,
    string Reason);

public sealed record ReviseCurriculumPlanRequest(
    string Name,
    string Reason);

public sealed record CopyCurriculumPlanRequest(
    string? Name,
    string Reason);

public sealed record UpdateCurriculumPlanRequest(
    string Name,
    string Reason);

public sealed record SetCurriculumPlanGradeSubjectRequest(
    Guid SubjectId,
    int WeeklyHours,
    string Reason);

public sealed record CurriculumPlanTransitionRequest(string Reason);
