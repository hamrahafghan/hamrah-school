namespace HamrahSchool.API.Contracts.Students;

public sealed record StudentListResponse(
    IReadOnlyList<StudentResponse> Items,
    int TotalCount,
    int Page,
    int PageSize
);
