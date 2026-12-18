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

    // اسناد هویتی
    string? StudentTazkiraNumber,

    // اطلاعات تکمیلی
    string? HealthStatus,
    string? PhotoPath,

    DateTime CreatedAtUtc,
    bool IsActive,

    // پرونده‌های اداری شاگرد در مکاتب
    IReadOnlyList<StudentSchoolRecordHistoryResponse> SchoolRecords
);

public sealed record StudentSchoolRecordHistoryResponse(
    Guid StudentSchoolRecordId,

    Guid SchoolId,
    string SchoolName,

    string StudentNumber,
    string? FoundationNumber,

    DateOnly AdmissionDate,
    StudentSchoolRecordStatus Status,

    DateTime CreatedAtUtc,
    DateTime? UpdatedAtUtc,

    // تاریخچه تغییر وضعیت همین پرونده
    IReadOnlyList<StudentSchoolRecordStatusHistoryResponse> StatusHistory,

    // تاریخچه ثبت‌نام‌های تعلیمی همین پرونده
    IReadOnlyList<StudentEnrollmentHistoryResponse> Enrollments
);

public sealed record StudentSchoolRecordStatusHistoryResponse(
    Guid HistoryId,

    StudentSchoolRecordStatus? PreviousStatus,
    StudentSchoolRecordStatus NewStatus,

    DateTime ChangedAtUtc,
    string Reason,

    Guid? ChangedByUserId
);

public sealed record StudentEnrollmentHistoryResponse(
    Guid EnrollmentId,

    Guid AcademicYearId,
    string AcademicYearName,

    Guid GradeId,
    int GradeNumber,
    string GradeName,

    Guid ClassSectionId,
    string SectionName,

    DateTime EnrolledAtUtc,
    DateTime? EndedAtUtc,

    EnrollmentStatus Status,

    // تاریخچه تغییرات صنف در همین ثبت‌نام
    IReadOnlyList<StudentEnrollmentClassChangeHistoryResponse> ClassChanges
);

public sealed record StudentEnrollmentClassChangeHistoryResponse(
    Guid ChangeId,

    Guid PreviousClassSectionId,
    string PreviousSectionName,

    Guid NewClassSectionId,
    string NewSectionName,

    DateTime ChangedAtUtc,
    string Reason
);
