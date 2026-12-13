using HamrahSchool.Core.Enums;

namespace HamrahSchool.API.Contracts.AcademicCalendarTemplates;

public sealed record CreateAcademicCalendarTemplateRequest(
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
    Guid? SchoolId
);