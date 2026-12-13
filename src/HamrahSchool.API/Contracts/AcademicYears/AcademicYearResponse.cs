namespace HamrahSchool.API.Contracts.AcademicYears;

public sealed record AcademicYearResponse(
    Guid Id,
    Guid SchoolId,
    string Name,
    DateOnly StartDate,
    DateOnly EndDate,
    DateTime CreatedAtUtc,
    bool IsActive
);