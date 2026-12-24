namespace HamrahSchool.API.Contracts.Students;

public sealed record UpdateStudentRequest(
    string Name,
    string FatherName,

    string? GrandfatherName,
    string? MotherName,

    string? BirthDate,
    string? BirthYear,
    string? BirthPlace,

    string? Province,
    string? District,
    string? Village,

    string? Gender,
    string? Nationality,
    string? Religion,

    string? FatherOccupation,
    string? FatherEducationLevel,
    string? MotherTongue,
    string? FatherTongue,

    string? StudentTazkiraNumber,
    string? FatherTazkiraNumber,

    string? GuardianName,
    string? GuardianPhone,

    string? CurrentAddress,
    string? PermanentAddress,

    string? HealthStatus,
    string? PhotoPath,

    string? FoundationNumber,

    string? BrotherName = null,
    string? PaternalUncleName = null,
    string? MaternalUncleName = null,
    string? PaternalCousinName = null,
    string? MaternalCousinName = null
);
