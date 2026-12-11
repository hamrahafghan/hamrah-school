namespace HamrahSchool.API.Contracts.Schools;

public sealed record SchoolResponse(
    Guid Id,
    string Name,
    DateTime CreatedAtUtc,
    bool IsActive
);
