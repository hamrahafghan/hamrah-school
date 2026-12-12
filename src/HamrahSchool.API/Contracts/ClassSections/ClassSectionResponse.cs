namespace HamrahSchool.API.Contracts.ClassSections;

public sealed record ClassSectionResponse(
    Guid Id,
    Guid AcademicYearId,
    string AcademicYearName,
    Guid GradeId,
    int GradeNumber,
    string GradeName,
    string Name,
    DateTime CreatedAtUtc,
    bool IsActive
);