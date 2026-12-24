namespace HamrahSchool.API.Contracts.TeacherTeaching;

public sealed record CreateTeacherSubjectSpecialtyRequest(
    Guid SubjectId);

public sealed record TeacherSubjectSpecialtyResponse(
    Guid Id,
    Guid TeacherId,
    Guid SubjectId,
    string SubjectCode,
    string SubjectName,
    bool IsActive);

public sealed record CreatePrimaryClassroomAssignmentsRequest(
    Guid AcademicYearId,
    Guid ClassSectionId,
    Guid CurriculumPlanId);

public sealed record CreateTeacherAssignmentRequest(
    Guid AcademicYearId,
    Guid ClassSectionId,
    Guid GradeSubjectId);

public sealed record TeacherAssignmentResponse(
    Guid Id,
    Guid AcademicYearId,
    Guid ClassSectionId,
    string ClassSectionName,
    int GradeNumber,
    Guid GradeSubjectId,
    Guid SubjectId,
    string SubjectName,
    int WeeklyHours,
    Guid TeacherId,
    string TeacherNumber,
    string TeacherName,
    bool IsActive);
