namespace HamrahSchool.API.Contracts.TeacherEducations;

public record UpdateTeacherEducationRequest(
    string Degree,
    string FieldOfStudy,
    string InstitutionName,
    int GraduationYear
);
