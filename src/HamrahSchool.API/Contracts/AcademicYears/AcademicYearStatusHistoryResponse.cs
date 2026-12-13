using HamrahSchool.Core.Enums;

namespace HamrahSchool.API.Contracts.AcademicYears;

public record AcademicYearStatusHistoryResponse(
    Guid Id,
    Guid AcademicYearId,
    AcademicYearStatus? PreviousStatus,
    AcademicYearStatus NewStatus,
    DateTime ChangedAtUtc,
    string Reason,
    Guid? ChangedByUserId
);