namespace HamrahSchool.API.Contracts.TeacherEducations;

public record CreateTeacherEducationRequest(
    string Degree,
    string FieldOfStudy,
    string InstitutionName,
    int GraduationYear
);
