using HamrahSchool.Core.Enums;

namespace HamrahSchool.API.Contracts.AcademicCalendarTemplates;

public sealed record UpdateAcademicCalendarTemplateRequest(
    string Name,
    ClimateZone ClimateZone,
    int TeachingEndOffset,
    int OrdinaryExamStartOffset,
    int OrdinaryExamEndOffset,
    int ResultsEntryOffset,
    int ResultsApprovalOffset,
    int ConditionalExamStartOffset,
    int ConditionalExamEndOffset,
    int ClosureOffset
);