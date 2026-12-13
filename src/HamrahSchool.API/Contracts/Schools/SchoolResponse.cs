using HamrahSchool.Core.Enums;

namespace HamrahSchool.API.Contracts.Schools;

public sealed record SchoolResponse(
    Guid Id,
    string Name,
    ClimateZone ClimateZone,
    DateTime CreatedAtUtc,
    bool IsActive
);