namespace HamrahSchool.API.Contracts.Teachers;

public record TeacherListResponse(
    IReadOnlyList<TeacherResponse> Items,
    int TotalCount,
    int Page,
    int PageSize
);