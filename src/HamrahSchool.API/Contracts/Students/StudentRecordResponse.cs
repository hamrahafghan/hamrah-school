using HamrahSchool.Core.Entities;

namespace HamrahSchool.API.Contracts.Students;

public sealed record StudentRecordResponse(
    Guid StudentId,

    // مشخصات هویتی
    string Name,
    string FatherName,
    string? GrandfatherName,
    string? MotherName,
    string? BirthDate,
    string? BirthYear,
    string? BirthPlace,

    // محل سکونت
    string? Province,
    string? District,
    string? Village,
    string? CurrentAddress,
    string? PermanentAddress,

    // مشخصات فردی
    string? Gender,
    string? Nationality,
    string? Religion,

    // مشخصات خانواده
    string? FatherOccupation,
    string? FatherEducationLevel,
    string? MotherTongue,
    string? FatherTongue,
    string? FatherTazkiraNumber,
    string? GuardianName,
    string? GuardianPhone,

    // اسناد
    string? StudentTazkiraNumber,
    string? FoundationNumber,

    // اطلاعات تکمیلی
    string? HealthStatus,
    string? PhotoPath,

    DateTime CreatedAtUtc,
    bool IsActive,

    // تاریخچه ثبت‌نام‌ها
    IReadOnlyList<StudentEnrollmentHistoryResponse> Enrollments
);

public sealed record StudentEnrollmentHistoryResponse(
    Guid EnrollmentId,

    Guid SchoolId,
    string SchoolName,

    Guid AcademicYearId,
    string AcademicYearName,

    Guid GradeId,
    int GradeNumber,
    string GradeName,

    Guid ClassSectionId,
    string SectionName,

    DateTime EnrolledAtUtc,
    DateTime? EndedAtUtc,

    EnrollmentStatus Status
);