namespace HamrahSchool.API.Contracts.TeacherEducations;

public record TeacherEducationResponse(
    Guid Id,
    Guid TeacherId,
    string Degree,
    string FieldOfStudy,
    string InstitutionName,
    int GraduationYear,
    DateTime CreatedAtUtc
);
