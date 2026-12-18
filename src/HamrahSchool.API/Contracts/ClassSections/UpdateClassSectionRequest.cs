namespace HamrahSchool.API.Contracts.ClassSections;

public sealed record UpdateClassSectionRequest
{
    public string Name { get; init; } = string.Empty;
}
