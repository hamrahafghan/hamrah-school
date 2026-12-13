using HamrahSchool.Core.Enums;

namespace HamrahSchool.API.Contracts.Schools;

public sealed record CreateSchoolRequest(
    string Name,
    ClimateZone ClimateZone
);