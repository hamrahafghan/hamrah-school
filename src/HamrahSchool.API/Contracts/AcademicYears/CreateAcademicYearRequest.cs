namespace HamrahSchool.API.Contracts.AcademicYears;

public sealed record CreateAcademicYearRequest(
    string Name,
    DateOnly StartDate,
    DateOnly EndDate
);