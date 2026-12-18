namespace HamrahSchool.Infrastructure.Identity;

public static class RoleNames
{
    // نقش سراسری سیستم
    public const string SystemAdmin = "SystemAdmin";

    // نقش‌های مربوط به هر مکتب
    public const string Teacher = "Teacher";
    public const string HeadTeacher = "HeadTeacher";
    public const string TeachingDirector = "TeachingDirector";
    public const string SchoolPrincipal = "SchoolPrincipal";
    public const string EducationSupervisor = "EducationSupervisor";

    public static readonly IReadOnlyList<string> SchoolRoles =
    [
        Teacher,
        HeadTeacher,
        TeachingDirector,
        SchoolPrincipal,
        EducationSupervisor
    ];

    public static readonly IReadOnlyList<string> AllRoles =
    [
        SystemAdmin,
        .. SchoolRoles
    ];
}
