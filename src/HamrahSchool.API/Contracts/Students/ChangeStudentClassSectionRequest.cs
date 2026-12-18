namespace HamrahSchool.API.Contracts.Students;

public sealed class ChangeStudentClassSectionRequest
{
    public Guid ClassSectionId { get; set; }

    public string Reason { get; set; } = string.Empty;
}
