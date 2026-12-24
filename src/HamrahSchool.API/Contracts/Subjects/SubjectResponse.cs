namespace HamrahSchool.API.Contracts.Subjects;

public sealed record SubjectResponse(
    Guid Id,
    string Code,
    string Name,
    bool IsActive
);
