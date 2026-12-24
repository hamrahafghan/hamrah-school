namespace HamrahSchool.API.Contracts.Subjects;

public sealed record GradeSubjectResponse(
    Guid Id,
    Guid CurriculumPlanId,
    Guid SubjectId,
    string SubjectCode,
    string SubjectName,
    int GradeNumber,
    int WeeklyHours,
    bool IsActive
);
