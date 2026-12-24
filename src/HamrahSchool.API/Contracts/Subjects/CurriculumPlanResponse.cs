namespace HamrahSchool.API.Contracts.Subjects;

public sealed record CurriculumPlanResponse(
    Guid Id,
    string Name,
    string EffectiveFromAcademicYear,
    bool IsActive,
    bool IsApproved,
    DateTime CreatedAtUtc,
    int SubjectCount
);
