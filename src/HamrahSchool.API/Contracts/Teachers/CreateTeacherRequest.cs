using System.ComponentModel.DataAnnotations;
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
    [property: Range(
        3,
        36,
        ErrorMessage = "ظرفیت تدریس هفتگی استاد باید بین ۳ تا ۳۶ جلسه ۴۵ دقیقه‌ای باشد.")]
    int WeeklyTeachingHours = 30,
    bool HasPrimaryClassroomQualification = false
);
