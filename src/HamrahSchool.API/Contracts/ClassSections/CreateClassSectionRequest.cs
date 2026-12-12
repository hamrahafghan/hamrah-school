namespace HamrahSchool.API.Contracts.ClassSections;

public sealed record CreateClassSectionRequest
{
    public Guid GradeId { get; init; }

    public string Name { get; init; } = string.Empty;
}