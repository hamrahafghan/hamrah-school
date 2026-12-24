namespace HamrahSchool.API.Contracts.Subjects;

public sealed record UpdateGradeSubjectRequest(
    Guid SubjectId,
    int WeeklyHours
);
