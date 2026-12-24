namespace HamrahSchool.API.Contracts.ClassSections;

public sealed record GradeOptionResponse(
    Guid Id,
    int GradeNumber,
    string Name);
