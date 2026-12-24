namespace HamrahSchool.API.Contracts.Subjects;

public sealed record CreateCurriculumPlanRequest(
    string Name,
    string EffectiveFromAcademicYear
);
