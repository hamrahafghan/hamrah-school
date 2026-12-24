namespace HamrahSchool.API.Contracts.Subjects;

public sealed record CreateSubjectRequest(
    string Code,
    string Name
);
