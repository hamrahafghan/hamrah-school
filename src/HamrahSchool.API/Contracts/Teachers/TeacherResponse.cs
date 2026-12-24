using HamrahSchool.Core.Enums;

namespace HamrahSchool.API.Contracts.Teachers;

public record TeacherResponse(
    Guid Id,
    Guid SchoolId,
    string TeacherNumber,
    string FirstName,
    string LastName,
    string FatherName,
    string? GrandfatherName,
    TeacherGender Gender,
    DateOnly? DateOfBirth,
    string? NationalId,
    string? PhoneNumber,
    string? PermanentAddress,
    string? CurrentAddress,
    string? PhotoPath,
    int WeeklyTeachingHours,
    bool HasPrimaryClassroomQualification,
    DateTime CreatedAtUtc,
    bool IsActive
);
