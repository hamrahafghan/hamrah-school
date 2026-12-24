using HamrahSchool.Core.Entities;

namespace HamrahSchool.API.Contracts.Students;

public sealed record StudentResponse(
    // هویت اصلی شاگرد
    Guid Id,

    // پرونده اداری در مکتب
    Guid StudentSchoolRecordId,
    Guid SchoolId,
    string StudentNumber,
    string? FoundationNumber,
    DateOnly AdmissionDate,
    StudentSchoolRecordStatus RecordStatus,

    // ثبت‌نام تعلیمی
    Guid EnrollmentId,
    Guid AcademicYearId,
    Guid ClassSectionId,
    DateTime EnrolledAtUtc,
    DateTime? EndedAtUtc,
    EnrollmentStatus EnrollmentStatus,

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

    // اسناد هویتی
    string? StudentTazkiraNumber,
    string? FatherTazkiraNumber,

    // اطلاعات سرپرست
    string? GuardianName,
    string? GuardianPhone,

    // اقارب نزدیک
    string? BrotherName,
    string? PaternalUncleName,
    string? MaternalUncleName,
    string? PaternalCousinName,
    string? MaternalCousinName,

    // اطلاعات تکمیلی
    string? HealthStatus,
    string? PhotoPath,

    DateTime CreatedAtUtc,
    bool IsActive
);