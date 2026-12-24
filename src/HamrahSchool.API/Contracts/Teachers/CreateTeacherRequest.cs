using HamrahSchool.Core.Enums;

namespace HamrahSchool.API.Contracts.Teachers;

public record CreateTeacherRequest(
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
    int WeeklyTeachingHours = 30,
    bool HasPrimaryClassroomQualification = false
);
