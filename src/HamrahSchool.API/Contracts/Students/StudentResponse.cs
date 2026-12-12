using HamrahSchool.Core.Entities;

namespace HamrahSchool.API.Contracts.Students;

public sealed record StudentResponse(
    Guid Id,
    Guid EnrollmentId,
    Guid ClassSectionId,
    DateTime EnrolledAtUtc,
    EnrollmentStatus EnrollmentStatus,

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
    string? CurrentAddress,
    string? PermanentAddress,

    string? Gender,
    string? Nationality,
    string? Religion,

    string? FatherOccupation,
    string? FatherEducationLevel,
    string? MotherTongue,
    string? FatherTongue,

    string? StudentTazkiraNumber,
    string? FatherTazkiraNumber,
    string? FoundationNumber,

    string? GuardianName,
    string? GuardianPhone,

    string? HealthStatus,
    string? PhotoPath,

    DateTime CreatedAtUtc,
    bool IsActive
);
