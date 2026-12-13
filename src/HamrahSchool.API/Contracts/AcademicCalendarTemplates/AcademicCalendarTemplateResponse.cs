using HamrahSchool.Core.Enums;

namespace HamrahSchool.API.Contracts.AcademicCalendarTemplates;

public sealed record AcademicCalendarTemplateResponse(
    Guid Id,
    Guid? SchoolId,
    string Name,
    ClimateZone ClimateZone,
    int TeachingEndOffset,
    int OrdinaryExamStartOffset,
    int OrdinaryExamEndOffset,
    int ResultsEntryOffset,
    int ResultsApprovalOffset,
    int ConditionalExamStartOffset,
    int ConditionalExamEndOffset,
    int ClosureOffset,
    bool IsActive,
    DateTime CreatedAtUtc
);