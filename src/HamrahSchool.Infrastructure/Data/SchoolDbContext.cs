using HamrahSchool.Core.Entities;
using HamrahSchool.Core.Enums;
using HamrahSchool.Core.ValueObjects;
using HamrahSchool.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace HamrahSchool.Infrastructure.Data;

public class SchoolDbContext
    : IdentityDbContext<ApplicationUser, ApplicationRole, Guid>
{
    public SchoolDbContext(DbContextOptions<SchoolDbContext> options)
        : base(options)
    {
    }

    public DbSet<School> Schools => Set<School>();

    public DbSet<StudentEnrollmentClassChange> StudentEnrollmentClassChanges
        => Set<StudentEnrollmentClassChange>();

    public DbSet<Student> Students => Set<Student>();

    public DbSet<StudentSchoolRecord> StudentSchoolRecords
        => Set<StudentSchoolRecord>();

    public DbSet<StudentSchoolRecordStatusHistory> StudentSchoolRecordStatusHistories
        => Set<StudentSchoolRecordStatusHistory>();

    public DbSet<StudentAnnualDeprivationRecord> StudentAnnualDeprivationRecords
        => Set<StudentAnnualDeprivationRecord>();

    public DbSet<StudentEnrollment> StudentEnrollments
        => Set<StudentEnrollment>();

    public DbSet<SchoolUserMembership> SchoolUserMemberships
        => Set<SchoolUserMembership>();

    public DbSet<MembershipRole> MembershipRoles
        => Set<MembershipRole>();

    public DbSet<SchoolUserMembershipStatusHistory>
        SchoolUserMembershipStatusHistories
        => Set<SchoolUserMembershipStatusHistory>();

    public DbSet<CurriculumPlan> CurriculumPlans
        => Set<CurriculumPlan>();

    public DbSet<CurriculumPlanAuditEvent> CurriculumPlanAuditEvents
        => Set<CurriculumPlanAuditEvent>();

    public DbSet<Subject> Subjects
        => Set<Subject>();

    public DbSet<GradeSubject> GradeSubjects
        => Set<GradeSubject>();

    public DbSet<SubjectMarkSheet> SubjectMarkSheets
        => Set<SubjectMarkSheet>();

    public DbSet<SubjectMarkSheetEntry> SubjectMarkSheetEntries
        => Set<SubjectMarkSheetEntry>();

    public DbSet<SubjectMarkSheetRevision> SubjectMarkSheetRevisions
        => Set<SubjectMarkSheetRevision>();

    public DbSet<AcademicYear> AcademicYears
        => Set<AcademicYear>();

    public DbSet<AcademicYearStatusHistory> AcademicYearStatusHistories
        => Set<AcademicYearStatusHistory>();

    public DbSet<Grade> Grades
        => Set<Grade>();

    public DbSet<ClassSection> ClassSections
        => Set<ClassSection>();

    public DbSet<AcademicCalendarTemplate> AcademicCalendarTemplates
        => Set<AcademicCalendarTemplate>();

    public DbSet<Teacher> Teachers
        => Set<Teacher>();

    public DbSet<TeacherEducation> TeacherEducations
        => Set<TeacherEducation>();

    public DbSet<TeacherSubjectSpecialty> TeacherSubjectSpecialties
        => Set<TeacherSubjectSpecialty>();

    public DbSet<TeacherAssignment> TeacherAssignments
        => Set<TeacherAssignment>();

    public DbSet<PrimaryClassroomAssignmentGroup> PrimaryClassroomAssignmentGroups
        => Set<PrimaryClassroomAssignmentGroup>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // =====================================================
        // School User Memberships
        // =====================================================

        modelBuilder.Entity<SchoolUserMembership>(entity =>
        {
            entity.ToTable("SchoolUserMemberships");

            entity.HasKey(m => m.Id);

            entity.Property(m => m.UserId)
                .IsRequired();

            entity.Property(m => m.SchoolId)
                .IsRequired();

            entity.Property(m => m.IsActive)
                .IsRequired();

            entity.Property(m => m.CreatedAt)
                .IsRequired();

            entity.HasOne<ApplicationUser>()
                .WithMany()
                .HasForeignKey(m => m.UserId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne<School>()
                .WithMany()
                .HasForeignKey(m => m.SchoolId)
                .OnDelete(DeleteBehavior.Restrict);

            // هر کاربر در هر مکتب فقط یک عضویت داشته باشد.
            entity.HasIndex(m => new
            {
                m.UserId,
                m.SchoolId
            })
            .IsUnique()
            .HasDatabaseName("UX_SchoolUserMemberships_User_School");

            // کلید مرکب برای کنترل تعلق استاد به همان مکتب.
            entity.HasAlternateKey(m => new
            {
                m.Id,
                m.SchoolId
            });

            entity.HasIndex(m => m.SchoolId);
            entity.HasIndex(m => m.UserId);
        });

        // =====================================================
        // Teacher Membership Relationship
        // =====================================================

        modelBuilder.Entity<Teacher>(entity =>
        {
            entity.HasAlternateKey(t => new
            {
                t.Id,
                t.SchoolId
            });
        });

        modelBuilder.Entity<SchoolUserMembership>()
            .HasOne<Teacher>()
            .WithMany()
            .HasForeignKey(m => new
            {
                m.TeacherId,
                m.SchoolId
            })
            .HasPrincipalKey(t => new
            {
                t.Id,
                t.SchoolId
            })
            .OnDelete(DeleteBehavior.Restrict);

        // =====================================================
        // Membership Roles
        // =====================================================

        modelBuilder.Entity<MembershipRole>(entity =>
        {
            entity.ToTable("MembershipRoles");

            entity.HasKey(r => r.Id);

            entity.Property(r => r.AssignedAtUtc)
                .IsRequired();

            entity.Property(r => r.IsActive)
                .IsRequired();

            entity.HasOne<SchoolUserMembership>()
                .WithMany()
                .HasForeignKey(r => r.MembershipId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne<ApplicationRole>()
                .WithMany()
                .HasForeignKey(r => r.RoleId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne<ApplicationUser>()
                .WithMany()
                .HasForeignKey(r => r.AssignedByUserId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne<ApplicationUser>()
                .WithMany()
                .HasForeignKey(r => r.RevokedByUserId)
                .OnDelete(DeleteBehavior.Restrict);

            // جلوگیری از تخصیص هم‌زمان یک نقش به یک عضویت.
            entity.HasIndex(r => new
            {
                r.MembershipId,
                r.RoleId
            })
            .IsUnique()
            .HasDatabaseName("UX_MembershipRoles_Active")
            .HasFilter("\"IsActive\" = 1");

            entity.HasIndex(r => r.MembershipId);
            entity.HasIndex(r => r.RoleId);
        });

        // =====================================================
        // School User Membership Status History
        // =====================================================

        modelBuilder.Entity<SchoolUserMembershipStatusHistory>(entity =>
        {
            entity.ToTable("SchoolUserMembershipStatusHistories");

            entity.HasKey(h => h.Id);

            entity.Property(h => h.PreviousIsActive)
                .IsRequired(false);

            entity.Property(h => h.NewIsActive)
                .IsRequired();

            entity.Property(h => h.ChangedAtUtc)
                .IsRequired();

            entity.Property(h => h.ChangedByUserId)
                .IsRequired(false);

            entity.Property(h => h.Reason)
                .HasMaxLength(500)
                .IsRequired(false);

            entity.HasOne<SchoolUserMembership>()
                .WithMany()
                .HasForeignKey(h => h.MembershipId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne<ApplicationUser>()
                .WithMany()
                .HasForeignKey(h => h.ChangedByUserId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasIndex(h => new
            {
                h.MembershipId,
                h.ChangedAtUtc
            })
            .HasDatabaseName(
                "IX_SchoolUserMembershipStatusHistories_Membership_ChangedAtUtc");
        });

        // =====================================================
        // Schools
        // =====================================================

        modelBuilder.Entity<School>(entity =>
        {
            entity.ToTable("Schools");

            entity.HasKey(s => s.Id);

            entity.Property(s => s.Name)
                .HasMaxLength(200)
                .IsRequired();

            entity.Property(s => s.ClimateZone)
                .HasConversion<int>()
                .HasDefaultValue(
                    HamrahSchool.Core.Enums.ClimateZone.Cold)
                .HasSentinel(
                    (HamrahSchool.Core.Enums.ClimateZone)0)
                .IsRequired();

            entity.Property(s => s.CreatedAtUtc)
                .IsRequired();

            entity.Property(s => s.IsActive)
                .IsRequired();

            entity.HasIndex(s => s.Name);
        });

        // =====================================================
        // Teachers
        // =====================================================

        modelBuilder.Entity<Teacher>(entity =>
        {
            entity.ToTable("Teachers");

            entity.HasKey(t => t.Id);

            entity.Property(t => t.TeacherNumber)
                .HasMaxLength(20)
                .IsRequired();

            entity.Property(t => t.FirstName)
                .HasMaxLength(100)
                .IsRequired();

            entity.Property(t => t.LastName)
                .HasMaxLength(100)
                .IsRequired();

            entity.Property(t => t.FatherName)
                .HasMaxLength(100)
                .IsRequired();

            entity.Property(t => t.GrandfatherName)
                .HasMaxLength(100);

            entity.Property(t => t.Gender)
                .HasConversion<int>()
                .IsRequired();

            entity.Property(t => t.NationalId)
                .HasMaxLength(50);

            entity.Property(t => t.PhoneNumber)
                .HasMaxLength(30);

            entity.Property(t => t.PermanentAddress)
                .HasMaxLength(500);

            entity.Property(t => t.CurrentAddress)
                .HasMaxLength(500);

            entity.Property(t => t.PhotoPath)
                .HasMaxLength(500);

            entity.Property(t => t.CreatedAtUtc)
                .IsRequired();

            entity.Property(t => t.IsActive)
                .IsRequired();

            entity.Property(t => t.WeeklyTeachingHours)
                .HasDefaultValue(30)
                .IsRequired();

            entity.Property(t => t.HasPrimaryClassroomQualification)
                .HasDefaultValue(false)
                .IsRequired();

            entity.HasOne<School>()
                .WithMany()
                .HasForeignKey(t => t.SchoolId)
                .OnDelete(DeleteBehavior.Restrict);

            // شماره استاد در هر مکتب یکتا باشد.
            entity.HasIndex(t => new
            {
                t.SchoolId,
                t.TeacherNumber
            })
            .IsUnique();

            // شماره تذکره در هر مکتب یکتا باشد.
            entity.HasIndex(t => new
            {
                t.SchoolId,
                t.NationalId
            })
            .IsUnique()
            .HasFilter(
                "\"NationalId\" IS NOT NULL AND \"NationalId\" <> ''");

            entity.HasIndex(t => t.SchoolId);
        });

        // =====================================================
        // Teacher Subject Specialties
        // =====================================================

        modelBuilder.Entity<TeacherSubjectSpecialty>(entity =>
        {
            entity.ToTable("TeacherSubjectSpecialties");

            entity.HasKey(x => x.Id);

            entity.Property(x => x.CreatedAtUtc)
                .IsRequired();

            entity.Property(x => x.IsActive)
                .IsRequired();

            entity.HasOne<Teacher>()
                .WithMany()
                .HasForeignKey(x => x.TeacherId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne<Subject>()
                .WithMany()
                .HasForeignKey(x => x.SubjectId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasIndex(x => new
            {
                x.TeacherId,
                x.SubjectId
            })
            .IsUnique();
        });

        // =====================================================
        // Teacher Assignments
        // =====================================================

        modelBuilder.Entity<TeacherAssignment>(entity =>
        {
            entity.ToTable("TeacherAssignments");

            entity.HasKey(x => x.Id);

            entity.Property(x => x.CreatedAtUtc)
                .IsRequired();

            entity.Property(x => x.IsActive)
                .IsRequired();

            entity.HasOne<AcademicYear>()
                .WithMany()
                .HasForeignKey(x => x.AcademicYearId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne<ClassSection>()
                .WithMany()
                .HasForeignKey(x => x.ClassSectionId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne<GradeSubject>()
                .WithMany()
                .HasForeignKey(x => x.GradeSubjectId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne<Teacher>()
                .WithMany()
                .HasForeignKey(x => x.TeacherId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne<PrimaryClassroomAssignmentGroup>()
                .WithMany()
                .HasForeignKey(x => new
                {
                    x.PrimaryClassroomAssignmentGroupId,
                    x.AcademicYearId,
                    x.ClassSectionId,
                    x.TeacherId
                })
                .HasPrincipalKey(x => new
                {
                    x.Id,
                    x.AcademicYearId,
                    x.ClassSectionId,
                    x.TeacherId
                })
                .OnDelete(DeleteBehavior.Restrict);

            // هر مضمون در هر بخش صنفی فقط یک استاد فعال داشته باشد.
            entity.HasIndex(x => new
            {
                x.AcademicYearId,
                x.ClassSectionId,
                x.GradeSubjectId
            })
            .IsUnique()
            .HasFilter("\"IsActive\" = 1");

            entity.HasIndex(x => new
            {
                x.TeacherId,
                x.AcademicYearId
            });
        });

        modelBuilder.Entity<PrimaryClassroomAssignmentGroup>(entity =>
        {
            entity.ToTable("PrimaryClassroomAssignmentGroups");
            entity.HasKey(x => x.Id);
            entity.HasAlternateKey(x => new
            {
                x.Id, x.AcademicYearId, x.ClassSectionId, x.TeacherId
            });
            entity.Property(x => x.CreatedAtUtc).IsRequired();
            entity.Property(x => x.IsActive).IsRequired();
            entity.HasOne<ClassSection>().WithMany()
                .HasForeignKey(x => new { x.ClassSectionId, x.AcademicYearId })
                .HasPrincipalKey(x => new { x.Id, x.AcademicYearId })
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Teacher>().WithMany()
                .HasForeignKey(x => x.TeacherId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(x => new { x.AcademicYearId, x.ClassSectionId })
                .IsUnique()
                .HasFilter("\"IsActive\" = 1");
        });

        // =====================================================
        // Teacher Educations
        // =====================================================

        modelBuilder.Entity<TeacherEducation>(entity =>
        {
            entity.ToTable("TeacherEducations");

            entity.HasKey(e => e.Id);

            entity.Property(e => e.Degree)
                .HasMaxLength(100)
                .IsRequired();

            entity.Property(e => e.FieldOfStudy)
                .HasMaxLength(150)
                .IsRequired();

            entity.Property(e => e.InstitutionName)
                .HasMaxLength(200)
                .IsRequired();

            entity.Property(e => e.GraduationYear)
                .IsRequired();

            entity.Property(e => e.CreatedAtUtc)
                .IsRequired();

            entity.HasOne<Teacher>()
                .WithMany()
                .HasForeignKey(e => e.TeacherId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasIndex(e => e.TeacherId);
        });

        // =====================================================
        // Academic Calendar Templates
        // =====================================================

        modelBuilder.Entity<AcademicCalendarTemplate>(entity =>
        {
            entity.ToTable("AcademicCalendarTemplates");

            entity.HasKey(t => t.Id);

            entity.Property(t => t.Name)
                .HasMaxLength(100)
                .IsRequired();

            entity.Property(t => t.ClimateZone)
                .HasConversion<int>()
                .IsRequired();

            entity.Property(t => t.TeachingEndOffset)
                .IsRequired();

            entity.Property(t => t.OrdinaryExamStartOffset)
                .IsRequired();

            entity.Property(t => t.OrdinaryExamEndOffset)
                .IsRequired();

            entity.Property(t => t.ResultsEntryOffset)
                .IsRequired();

            entity.Property(t => t.ResultsApprovalOffset)
                .IsRequired();

            entity.Property(t => t.ConditionalExamStartOffset)
                .IsRequired();

            entity.Property(t => t.ConditionalExamEndOffset)
                .IsRequired();

            entity.Property(t => t.ClosureOffset)
                .IsRequired();

            entity.Property(t => t.IsActive)
                .IsRequired();

            entity.Property(t => t.CreatedAtUtc)
                .IsRequired();

            entity.HasOne<School>()
                .WithMany()
                .HasForeignKey(t => t.SchoolId)
                .OnDelete(DeleteBehavior.Restrict);

            // هر منطقه در محدوده عمومی فقط یک الگوی فعال داشته باشد.
            entity.HasIndex(t => t.ClimateZone)
                .IsUnique()
                .HasFilter(
                    "\"SchoolId\" IS NULL AND \"IsActive\" = 1");

            // هر مکتب برای هر منطقه فقط یک الگوی اختصاصی فعال داشته باشد.
            entity.HasIndex(t => new
            {
                t.SchoolId,
                t.ClimateZone
            })
            .IsUnique()
            .HasFilter(
                "\"SchoolId\" IS NOT NULL AND \"IsActive\" = 1");

            entity.HasIndex(t => t.SchoolId);
        });

        // =====================================================
        // Students
        // =====================================================

        modelBuilder.Entity<Student>(entity =>
        {
            entity.ToTable("Students");

            entity.HasKey(s => s.Id);

            entity.Property(s => s.Name)
                .HasMaxLength(150)
                .IsRequired();

            entity.Property(s => s.FatherName)
                .HasMaxLength(150)
                .IsRequired();

            entity.Property(s => s.GrandfatherName)
                .HasMaxLength(150);

            entity.Property(s => s.MotherName)
                .HasMaxLength(150);

            entity.Property(s => s.BirthDate)
                .HasMaxLength(30);

            entity.Property(s => s.BirthYear)
                .HasMaxLength(20);

            entity.Property(s => s.BirthPlace)
                .HasMaxLength(150);

            entity.Property(s => s.Province)
                .HasMaxLength(100);

            entity.Property(s => s.District)
                .HasMaxLength(100);

            entity.Property(s => s.Village)
                .HasMaxLength(150);

            entity.Property(s => s.Gender)
                .HasMaxLength(30);

            entity.Property(s => s.Nationality)
                .HasMaxLength(100);

            entity.Property(s => s.Religion)
                .HasMaxLength(100);

            entity.Property(s => s.FatherOccupation)
                .HasMaxLength(150);

            entity.Property(s => s.FatherEducationLevel)
                .HasMaxLength(100);

            entity.Property(s => s.MotherTongue)
                .HasMaxLength(50);

            entity.Property(s => s.FatherTongue)
                .HasMaxLength(50);

            entity.Property(s => s.StudentTazkiraNumber)
                .HasMaxLength(100);

            entity.Property(s => s.FatherTazkiraNumber)
                .HasMaxLength(100);

            entity.Property(s => s.GuardianName)
                .HasMaxLength(150);

            entity.Property(s => s.GuardianPhone)
                .HasMaxLength(50);

            entity.Property(s => s.BrotherName)
                .HasMaxLength(150);

            entity.Property(s => s.PaternalUncleName)
                .HasMaxLength(150);

            entity.Property(s => s.MaternalUncleName)
                .HasMaxLength(150);

            entity.Property(s => s.PaternalCousinName)
                .HasMaxLength(150);

            entity.Property(s => s.MaternalCousinName)
                .HasMaxLength(150);

            entity.Property(s => s.CurrentAddress)
                .HasMaxLength(300);

            entity.Property(s => s.PermanentAddress)
                .HasMaxLength(300);

            entity.Property(s => s.HealthStatus)
                .HasMaxLength(500);

            entity.Property(s => s.PhotoPath)
                .HasMaxLength(500);

            entity.Property(s => s.CreatedAtUtc)
                .IsRequired();

            entity.Property(s => s.IsActive)
                .IsRequired();

            entity.HasIndex(s => s.Name);
        });

        // =====================================================
        // Student School Records
        // =====================================================

        modelBuilder.Entity<StudentSchoolRecord>(entity =>
        {
            entity.ToTable("StudentSchoolRecords");

            entity.HasKey(r => r.Id);

            entity.Property(r => r.StudentNumber)
                .HasMaxLength(30)
                .IsRequired();

            entity.Property(r => r.FoundationNumber)
                .HasMaxLength(100)
                .IsRequired(false);

            entity.Property(r => r.AdmissionDate)
                .IsRequired();

            entity.Property(r => r.Status)
                .IsRequired();

            entity.Property(r => r.CreatedAtUtc)
                .IsRequired();

            entity.Property(r => r.UpdatedAtUtc)
                .IsRequired(false);

            entity.HasOne<Student>()
                .WithMany()
                .HasForeignKey(r => r.StudentId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne<School>()
                .WithMany()
                .HasForeignKey(r => r.SchoolId)
                .OnDelete(DeleteBehavior.Restrict);

            // هر شاگرد در هر مکتب فقط یک پرونده اداری داشته باشد.
            entity.HasIndex(r => new
            {
                r.StudentId,
                r.SchoolId
            })
            .IsUnique()
            .HasDatabaseName(
                "UX_StudentSchoolRecords_Student_School");

            // شماره شاگردی در هر مکتب یکتا باشد.
            entity.HasIndex(r => new
            {
                r.SchoolId,
                r.StudentNumber
            })
            .IsUnique()
            .HasDatabaseName(
                "UX_StudentSchoolRecords_School_StudentNumber");

            entity.HasIndex(r => r.SchoolId);
            entity.HasIndex(r => r.StudentId);
        });

        // =====================================================
        // Student School Record Status History
        // =====================================================

        modelBuilder.Entity<StudentSchoolRecordStatusHistory>(entity =>
        {
            entity.ToTable("StudentSchoolRecordStatusHistories");

            entity.HasKey(h => h.Id);

            entity.Property(h => h.PreviousStatus)
                .IsRequired(false);

            entity.Property(h => h.NewStatus)
                .IsRequired();

            entity.Property(h => h.ChangedAtUtc)
                .IsRequired();

            entity.Property(h => h.Reason)
                .HasMaxLength(500)
                .IsRequired();

            entity.Property(h => h.ChangedByUserId)
                .IsRequired(false);

            entity.HasOne<StudentSchoolRecord>()
                .WithMany()
                .HasForeignKey(h => h.StudentSchoolRecordId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasIndex(h => new
            {
                h.StudentSchoolRecordId,
                h.ChangedAtUtc
            })
            .HasDatabaseName(
                "IX_StudentSchoolRecordStatusHistories_Record_ChangedAtUtc");
        });

        // =====================================================
        // Student Annual Deprivation Records
        // =====================================================

        modelBuilder.Entity<StudentAnnualDeprivationRecord>(entity =>
        {
            entity.ToTable("StudentAnnualDeprivationRecords");

            entity.HasKey(r => r.Id);

            entity.Property(r => r.IsDeprived)
                .IsRequired();

            entity.Property(r => r.TotalAbsenceDays)
                .IsRequired();

            entity.Property(r => r.EffectiveAbsenceDays)
                .IsRequired();

            entity.Property(r => r.RuleVersion)
                .HasMaxLength(50)
                .IsRequired();

            entity.Property(r => r.CalculationDetails)
                .HasMaxLength(2000)
                .IsRequired();

            entity.Property(r => r.EvaluatedAtUtc)
                .IsRequired();

            entity.Property(r => r.IsFinalized)
                .IsRequired();

            entity.Property(r => r.FinalizedAtUtc)
                .IsRequired(false);

            entity.HasOne<StudentEnrollment>()
                .WithMany()
                .HasForeignKey(r => r.StudentEnrollmentId)
                .OnDelete(DeleteBehavior.Restrict);

            // برای هر ثبت‌نام فقط یک سابقه محرومیت سالانه مجاز است.
            entity.HasIndex(r => r.StudentEnrollmentId)
                .IsUnique()
                .HasDatabaseName(
                    "UX_StudentAnnualDeprivationRecords_Enrollment");
        });

        // =====================================================
        // Curriculum Plans
        // =====================================================

        modelBuilder.Entity<CurriculumPlan>(entity =>
        {
            entity.ToTable("CurriculumPlans", table =>
            {
                table.HasCheckConstraint(
                    "CK_CurriculumPlans_Status",
                    "\"Status\" BETWEEN 0 AND 4");
                table.HasCheckConstraint(
                    "CK_CurriculumPlans_ScopeVersion",
                    "(\"SchoolId\" IS NULL AND \"AcademicYearId\" IS NULL AND \"VersionNumber\" IS NULL) OR (\"SchoolId\" IS NOT NULL AND \"AcademicYearId\" IS NOT NULL AND \"VersionNumber\" IS NOT NULL AND \"VersionNumber\" >= 1)");
                table.HasCheckConstraint(
                    "CK_CurriculumPlans_StatusFields",
                    "(\"Status\" = 0 OR (\"SchoolId\" IS NOT NULL AND \"AcademicYearId\" IS NOT NULL AND \"VersionNumber\" >= 1 AND \"SubmittedAtUtc\" IS NOT NULL)) AND (\"Status\" NOT IN (2, 4) OR \"ApprovedAtUtc\" IS NOT NULL) AND (\"Status\" = 3 OR \"RejectedAtUtc\" IS NULL) AND (\"Status\" <> 3 OR \"RejectedAtUtc\" IS NOT NULL) AND (\"Status\" = 4 OR (\"SupersededAtUtc\" IS NULL AND \"SupersededByPlanId\" IS NULL)) AND (\"Status\" <> 4 OR (\"SupersededAtUtc\" IS NOT NULL AND \"SupersededByPlanId\" IS NOT NULL)) AND (\"Status\" IN (2, 4) OR \"ApprovedAtUtc\" IS NULL)");
                table.HasCheckConstraint(
                    "CK_CurriculumPlans_Lineage",
                    "(\"PreviousVersionPlanId\" IS NULL OR \"PreviousVersionPlanId\" <> \"Id\") AND (\"CopiedFromPlanId\" IS NULL OR \"CopiedFromPlanId\" <> \"Id\") AND (\"SupersededByPlanId\" IS NULL OR \"SupersededByPlanId\" <> \"Id\") AND (\"PreviousVersionPlanId\" IS NULL OR \"CopiedFromPlanId\" IS NULL) AND (\"SchoolId\" IS NULL OR ((\"PreviousVersionPlanId\" IS NULL AND \"VersionNumber\" = 1) OR (\"PreviousVersionPlanId\" IS NOT NULL AND \"VersionNumber\" >= 2)) )");
            });

            entity.HasKey(c => c.Id);

            entity.Property(c => c.Name)
                .HasMaxLength(200)
                .IsRequired();

            entity.Property(c => c.EffectiveFromAcademicYear)
                .HasMaxLength(50)
                .IsRequired();

            entity.Property(c => c.CreatedAtUtc)
                .IsRequired();

            entity.Ignore(c => c.IsActive);
            entity.Ignore(c => c.IsApproved);

            entity.Property(c => c.Status)
                .IsRequired()
                .HasDefaultValue(CurriculumPlanStatus.Draft);

            entity.Property(c => c.SchoolId)
                .IsRequired(false);

            entity.Property(c => c.AcademicYearId)
                .IsRequired(false);

            entity.Property(c => c.VersionNumber)
                .IsRequired(false);

            entity.HasOne<School>()
                .WithMany()
                .HasForeignKey(c => c.SchoolId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne<AcademicYear>()
                .WithMany()
                .HasForeignKey(c => new { c.SchoolId, c.AcademicYearId })
                .HasPrincipalKey(a => new { a.SchoolId, a.Id })
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne<CurriculumPlan>()
                .WithMany()
                .HasForeignKey(c => c.PreviousVersionPlanId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne<CurriculumPlan>()
                .WithMany()
                .HasForeignKey(c => c.CopiedFromPlanId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne<CurriculumPlan>()
                .WithMany()
                .HasForeignKey(c => c.SupersededByPlanId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasIndex(c => new
                {
                    c.SchoolId,
                    c.AcademicYearId,
                    c.VersionNumber
                })
                .IsUnique()
                .HasDatabaseName("UX_CurriculumPlans_School_Year_Version");

            entity.HasIndex(c => new
                {
                    c.SchoolId,
                    c.AcademicYearId
                })
                .IsUnique()
                .HasDatabaseName("UX_CurriculumPlans_OneApprovedPerSchoolYear")
                .HasFilter(
                    "\"Status\" = 2 AND \"SchoolId\" IS NOT NULL AND \"AcademicYearId\" IS NOT NULL");
        });

        modelBuilder.Entity<CurriculumPlanAuditEvent>(entity =>
        {
            entity.ToTable("CurriculumPlanAuditEvents", table =>
            {
                table.HasCheckConstraint(
                    "CK_CurriculumPlanAuditEvents_EventType",
                    "\"EventType\" BETWEEN 0 AND 6");
                table.HasCheckConstraint(
                    "CK_CurriculumPlanAuditEvents_Status",
                    "(\"FromStatus\" IS NULL OR \"FromStatus\" BETWEEN 0 AND 4) AND \"ToStatus\" BETWEEN 0 AND 4");
                table.HasCheckConstraint(
                    "CK_CurriculumPlanAuditEvents_Reason",
                    "length(trim(\"Reason\")) > 0");
            });

            entity.HasKey(e => e.Id);

            entity.Property(e => e.EventType)
                .IsRequired();

            entity.Property(e => e.ToStatus)
                .IsRequired();

            entity.Property(e => e.ActorId)
                .IsRequired();

            entity.Property(e => e.OccurredAtUtc)
                .IsRequired();

            entity.Property(e => e.Reason)
                .HasMaxLength(500)
                .IsRequired();

            entity.Property(e => e.BeforeHash)
                .HasMaxLength(64);

            entity.Property(e => e.AfterHash)
                .HasMaxLength(64);

            entity.HasOne<CurriculumPlan>()
                .WithMany()
                .HasForeignKey(e => e.PlanId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne<School>()
                .WithMany()
                .HasForeignKey(e => e.SchoolId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne<AcademicYear>()
                .WithMany()
                .HasForeignKey(e => new { e.SchoolId, e.AcademicYearId })
                .HasPrincipalKey(a => new { a.SchoolId, a.Id })
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasIndex(e => new { e.PlanId, e.OccurredAtUtc })
                .HasDatabaseName("IX_CurriculumPlanAuditEvents_Plan_Occurred");

            entity.HasIndex(e => e.CorrelationId)
                .HasDatabaseName("IX_CurriculumPlanAuditEvents_Correlation");
        });

        // =====================================================
        // Subjects
        // =====================================================

        modelBuilder.Entity<Subject>(entity =>
        {
            entity.ToTable("Subjects");

            entity.HasKey(s => s.Id);

            entity.Property(s => s.Code)
                .HasMaxLength(50)
                .IsRequired();

            entity.Property(s => s.Name)
                .HasMaxLength(150)
                .IsRequired();

            entity.Property(s => s.IsActive)
                .IsRequired();

            entity.HasIndex(s => s.Code)
                .IsUnique();
        });

        // =====================================================
        // Grade Subjects
        // =====================================================

        modelBuilder.Entity<GradeSubject>(entity =>
        {
            entity.ToTable("GradeSubjects", table =>
            {
                table.HasCheckConstraint(
                    "CK_GradeSubjects_GradeNumber",
                    "\"GradeNumber\" BETWEEN 1 AND 12");
                table.HasCheckConstraint(
                    "CK_GradeSubjects_WeeklyHours",
                    "\"WeeklyHours\" BETWEEN 1 AND 40");
            });

            entity.HasKey(gs => gs.Id);

            entity.Property(gs => gs.GradeNumber)
                .IsRequired();

            entity.Property(gs => gs.WeeklyHours)
                .IsRequired();

            entity.Property(gs => gs.IsActive)
                .HasDefaultValue(true)
                .IsRequired();

            entity.HasOne<CurriculumPlan>()
                .WithMany()
                .HasForeignKey(gs => gs.CurriculumPlanId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne<Subject>()
                .WithMany()
                .HasForeignKey(gs => gs.SubjectId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasIndex(gs => new
            {
                gs.CurriculumPlanId,
                gs.GradeNumber,
                gs.SubjectId
            })
            .IsUnique();
        });

        // =====================================================
        // Academic Years
        // =====================================================

        modelBuilder.Entity<AcademicYear>(entity =>
        {
            entity.ToTable("AcademicYears", table =>
            {
                table.HasCheckConstraint(
                    "CK_AcademicYears_Status",
                    "\"Status\" BETWEEN 1 AND 4");
            });

            entity.HasKey(a => a.Id);

            entity.Property(a => a.Name)
                .HasMaxLength(50)
                .IsRequired();

            entity.Property(a => a.StartDate)
                .IsRequired();

            // حفظ نام ستون قدیمی برای انتقال امن اطلاعات موجود.
            entity.Property(a => a.ClosureDate)
                .HasColumnName("EndDate")
                .IsRequired();

            entity.Property(a => a.CreatedAtUtc)
                .IsRequired();

            entity.Property(a => a.Status)
                .IsRequired();

            entity.HasOne<School>()
                .WithMany()
                .HasForeignKey(a => a.SchoolId)
                .OnDelete(DeleteBehavior.Restrict);

            // نام هر سال تعلیمی در هر مکتب باید یکتا باشد.
            entity.HasIndex(a => new
            {
                a.SchoolId,
                a.Name
            })
            .IsUnique();

            // در هر مکتب فقط یک سال تعلیمی فعال مجاز است.
            entity.HasIndex(a => a.SchoolId)
                .IsUnique()
                .HasDatabaseName(
                    "UX_AcademicYears_OneActivePerSchool")
                .HasFilter("\"Status\" = 2");
        });

        // =====================================================
        // Academic Year Status History
        // =====================================================

        modelBuilder.Entity<AcademicYearStatusHistory>(entity =>
        {
            entity.ToTable("AcademicYearStatusHistories");

            entity.HasKey(h => h.Id);

            entity.Property(h => h.PreviousStatus)
                .IsRequired(false);

            entity.Property(h => h.NewStatus)
                .IsRequired();

            entity.Property(h => h.ChangedAtUtc)
                .IsRequired();

            entity.Property(h => h.Reason)
                .HasMaxLength(500)
                .IsRequired();

            entity.Property(h => h.ChangedByUserId)
                .IsRequired(false);

            entity.HasOne<AcademicYear>()
                .WithMany()
                .HasForeignKey(h => h.AcademicYearId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasIndex(h => new
            {
                h.AcademicYearId,
                h.ChangedAtUtc
            });
        });

        // =====================================================
        // Grades
        // =====================================================

        modelBuilder.Entity<Grade>(entity =>
        {
            entity.ToTable("Grades");

            entity.HasKey(g => g.Id);

            entity.Property(g => g.GradeNumber)
                .IsRequired();

            entity.Property(g => g.Name)
                .HasMaxLength(50)
                .IsRequired();

            entity.HasIndex(g => g.GradeNumber)
                .IsUnique();
        });

        // =====================================================
        // Class Sections
        // =====================================================

        modelBuilder.Entity<ClassSection>(entity =>
        {
            entity.ToTable("ClassSections");

            entity.HasKey(c => c.Id);

            entity.Property(c => c.Name)
                .HasMaxLength(50)
                .IsRequired();

            entity.Property(c => c.CreatedAtUtc)
                .IsRequired();

            entity.Property(c => c.IsActive)
                .IsRequired();

            entity.HasOne<AcademicYear>()
                .WithMany()
                .HasForeignKey(c => c.AcademicYearId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne<CurriculumPlan>()
                .WithMany()
                .HasForeignKey(c => c.CurriculumPlanId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne<Grade>()
                .WithMany()
                .HasForeignKey(c => c.GradeId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasIndex(c => c.CurriculumPlanId)
                .HasDatabaseName("IX_ClassSections_CurriculumPlanId");

            entity.HasIndex(c => new
            {
                c.AcademicYearId,
                c.GradeId,
                c.Name
            })
            .IsUnique();

            // کلید جایگزین برای کنترل تطابق سال تعلیمی ثبت‌نام و صنف.
            entity.HasAlternateKey(c => new
            {
                c.Id,
                c.AcademicYearId
            });
        });

        // =====================================================
        // Student Enrollments
        // =====================================================

        modelBuilder.Entity<StudentEnrollment>(entity =>
        {
            entity.ToTable("StudentEnrollments");

            entity.HasKey(e => e.Id);

            entity.HasAlternateKey(e => new
            {
                e.Id,
                e.AcademicYearId
            });

            entity.Property(e => e.EnrolledAtUtc)
                .IsRequired();

            entity.Property(e => e.EndedAtUtc)
                .IsRequired(false);

            entity.Property(e => e.Status)
                .IsRequired();

            // ارتباط ثبت‌نام با پرونده اداری شاگرد.
            entity.HasOne<StudentSchoolRecord>()
                .WithMany()
                .HasForeignKey(e => e.StudentSchoolRecordId)
                .OnDelete(DeleteBehavior.Restrict);

            // ارتباط مستقل با سال تعلیمی.
            entity.HasOne<AcademicYear>()
                .WithMany()
                .HasForeignKey(e => e.AcademicYearId)
                .OnDelete(DeleteBehavior.Restrict);

            // سال تعلیمی ثبت‌نام باید با سال تعلیمی صنف یکسان باشد.
            entity.HasOne<ClassSection>()
                .WithMany()
                .HasForeignKey(e => new
                {
                    e.ClassSectionId,
                    e.AcademicYearId
                })
                .HasPrincipalKey(c => new
                {
                    c.Id,
                    c.AcademicYearId
                })
                .OnDelete(DeleteBehavior.Restrict);

            // هر پرونده در هر سال تعلیمی فقط یک ثبت‌نام داشته باشد.
            entity.HasIndex(e => new
            {
                e.StudentSchoolRecordId,
                e.AcademicYearId
            })
            .IsUnique()
            .HasDatabaseName(
                "UX_StudentEnrollments_Record_AcademicYear");

            entity.HasIndex(e => e.StudentSchoolRecordId);
            entity.HasIndex(e => e.ClassSectionId);
            entity.HasIndex(e => e.AcademicYearId);
        });

        // =====================================================
        // Subject Mark Sheets
        // =====================================================

        modelBuilder.Entity<SubjectMarkSheet>(entity =>
        {
            entity.ToTable("SubjectMarkSheets");

            entity.HasKey(m => m.Id);

            // کلید مرکب برای اطمینان از تطابق شقه، سال و شعبه در ردیف‌ها.
            entity.HasAlternateKey(m => new
            {
                m.Id,
                m.AcademicYearId,
                m.ClassSectionId
            });

            entity.Property(m => m.Period)
                .HasConversion<int>()
                .IsRequired();

            entity.Property(m => m.WrittenMax)
                .IsRequired();

            entity.Property(m => m.OralMax)
                .IsRequired();

            entity.Property(m => m.ClassActivityMax)
                .IsRequired();

            entity.Property(m => m.HomeworkMax)
                .IsRequired();

            entity.Property(m => m.CreatedAtUtc)
                .IsRequired();

            entity.HasOne<AcademicYear>()
                .WithMany()
                .HasForeignKey(m => m.AcademicYearId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne<ClassSection>()
                .WithMany()
                .HasForeignKey(m => new
                {
                    m.ClassSectionId,
                    m.AcademicYearId
                })
                .HasPrincipalKey(c => new
                {
                    c.Id,
                    c.AcademicYearId
                })
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne<GradeSubject>()
                .WithMany()
                .HasForeignKey(m => m.GradeSubjectId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne<Teacher>()
                .WithMany()
                .HasForeignKey(m => m.TeacherId)
                .OnDelete(DeleteBehavior.Restrict);

            // برای هر مضمون، شعبه، سال و دوره فقط یک شقه مجاز است.
            entity.HasIndex(m => new
            {
                m.AcademicYearId,
                m.ClassSectionId,
                m.GradeSubjectId,
                m.Period
            })
            .IsUnique();
        });

        // =====================================================
        // Subject Mark Sheet Entries
        // =====================================================

        modelBuilder.Entity<SubjectMarkSheetEntry>(entity =>
        {
            entity.ToTable("SubjectMarkSheetEntries");

            entity.HasKey(e => e.Id);

            entity.Property(e => e.WrittenMark)
                .IsRequired();

            entity.Property(e => e.OralMark)
                .IsRequired();

            entity.Property(e => e.ClassActivityMark)
                .IsRequired();

            entity.Property(e => e.HomeworkMark)
                .IsRequired();

            // ردیف باید متعلق به همان شقه، سال و شعبه باشد.
            entity.HasOne<SubjectMarkSheet>()
                .WithMany()
                .HasForeignKey(e => new
                {
                    e.SubjectMarkSheetId,
                    e.AcademicYearId,
                    e.ClassSectionId
                })
                .HasPrincipalKey(m => new
                {
                    m.Id,
                    m.AcademicYearId,
                    m.ClassSectionId
                })
                .OnDelete(DeleteBehavior.Restrict);

            // ثبت‌نام شاگرد باید متعلق به همان سال تعلیمی باشد.
            entity.HasOne<StudentEnrollment>()
                .WithMany()
                .HasForeignKey(e => new
                {
                    e.StudentEnrollmentId,
                    e.AcademicYearId
                })
                .HasPrincipalKey(enrollment => new
                {
                    enrollment.Id,
                    enrollment.AcademicYearId
                })
                .OnDelete(DeleteBehavior.Restrict);

            // برای هر شاگرد در هر شقه فقط یک ردیف مجاز است.
            entity.HasIndex(e => new
            {
                e.SubjectMarkSheetId,
                e.StudentEnrollmentId
            })
            .IsUnique();

            entity.HasIndex(e => e.AcademicYearId);
            entity.HasIndex(e => e.ClassSectionId);
        });

        modelBuilder.Entity<SubjectMarkSheetRevision>(entity =>
        {
            entity.ToTable("SubjectMarkSheetRevisions");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Status).HasConversion<int>().IsRequired();
            entity.Property(x => x.ReturnReason).HasMaxLength(2000);
            entity.HasIndex(x => new { x.SubjectMarkSheetId, x.RevisionNumber }).IsUnique();
            entity.HasOne<SubjectMarkSheet>().WithMany().HasForeignKey(x => x.SubjectMarkSheetId).OnDelete(DeleteBehavior.Restrict);
        });

        // =====================================================
        // Student Enrollment Class Change History
        // =====================================================

        modelBuilder.Entity<StudentEnrollmentClassChange>(entity =>
        {
            entity.ToTable("StudentEnrollmentClassChanges");

            entity.HasKey(c => c.Id);

            entity.Property(c => c.ChangedAtUtc)
                .IsRequired();

            entity.Property(c => c.Reason)
                .HasMaxLength(500)
                .IsRequired();

            // تاریخچه باید متعلق به همان ثبت‌نام و همان سال تعلیمی باشد.
            entity.HasOne<StudentEnrollment>()
                .WithMany()
                .HasForeignKey(c => new
                {
                    c.StudentEnrollmentId,
                    c.AcademicYearId
                })
                .HasPrincipalKey(e => new
                {
                    e.Id,
                    e.AcademicYearId
                })
                .OnDelete(DeleteBehavior.Restrict);

            // صنف قبلی باید متعلق به همان سال تعلیمی باشد.
            entity.HasOne<ClassSection>()
                .WithMany()
                .HasForeignKey(c => new
                {
                    c.PreviousClassSectionId,
                    c.AcademicYearId
                })
                .HasPrincipalKey(s => new
                {
                    s.Id,
                    s.AcademicYearId
                })
                .OnDelete(DeleteBehavior.Restrict);

            // صنف جدید نیز باید متعلق به همان سال تعلیمی باشد.
            entity.HasOne<ClassSection>()
                .WithMany()
                .HasForeignKey(c => new
                {
                    c.NewClassSectionId,
                    c.AcademicYearId
                })
                .HasPrincipalKey(s => new
                {
                    s.Id,
                    s.AcademicYearId
                })
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasIndex(c => c.StudentEnrollmentId);
            entity.HasIndex(c => c.AcademicYearId);
        });
    }
}
