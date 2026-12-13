namespace HamrahSchool.API.Contracts.AcademicYears;

public sealed record UpdateAcademicYearDatesRequest(
    DateOnly StartDate,
    DateOnly EndDate
);