using HamrahSchool.Core.Entities;
using Microsoft.EntityFrameworkCore;

namespace HamrahSchool.Infrastructure.Data;

public class SchoolDbContext : DbContext
{
    public SchoolDbContext(DbContextOptions<SchoolDbContext> options)
        : base(options)
    {
    }

    public DbSet<School> Schools => Set<School>();
    public DbSet<Student> Students => Set<Student>();
    public DbSet<CurriculumPlan> CurriculumPlans => Set<CurriculumPlan>();
    public DbSet<Subject> Subjects => Set<Subject>();
    public DbSet<GradeSubject> GradeSubjects => Set<GradeSubject>();

    public DbSet<AcademicYear> AcademicYears => Set<AcademicYear>();
    public DbSet<AcademicYearStatusHistory> AcademicYearStatusHistories
        => Set<AcademicYearStatusHistory>();
    public DbSet<Grade> Grades => Set<Grade>();
    public DbSet<ClassSection> ClassSections => Set<ClassSection>();
    public DbSet<StudentEnrollment> StudentEnrollments => Set<StudentEnrollment>();
    public DbSet<AcademicCalendarTemplate> AcademicCalendarTemplates
    => Set<AcademicCalendarTemplate>();
    public DbSet<Teacher> Teachers => Set<Teacher>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // Schools
        modelBuilder.Entity<School>(entity =>
        {
            entity.ToTable("Schools");

            entity.HasKey(s => s.Id);

            entity.Property(s => s.Name)
                .HasMaxLength(200)
                .IsRequired();

entity.Property(s => s.ClimateZone)
    .HasConversion<int>()
    .HasDefaultValue(HamrahSchool.Core.Enums.ClimateZone.Cold)
    .HasSentinel((HamrahSchool.Core.Enums.ClimateZone)0)
    .IsRequired();
            entity.Property(s => s.CreatedAtUtc)
                .IsRequired();

            entity.Property(s => s.IsActive)
                .IsRequired();

            entity.HasIndex(s => s.Name);
        });
        // Teachers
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

    entity.HasOne<School>()
        .WithMany()
        .HasForeignKey(t => t.SchoolId)
        .OnDelete(DeleteBehavior.Restrict);

    // شماره استاد در هر مکتب یکتا باشد.
    entity.HasIndex(t => new
    {
        t.SchoolId,
        t.TeacherNumber
    }).IsUnique();

    // شماره تذکره در هر مکتب یکتا باشد؛ ثبت آن اختیاری است.
    entity.HasIndex(t => new
    {
        t.SchoolId,
        t.NationalId
    })
    .IsUnique()
    .HasFilter("\"NationalId\" IS NOT NULL AND \"NationalId\" <> ''");

    entity.HasIndex(t => t.SchoolId);
});
        // Academic Calendar Templates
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
        .HasFilter("\"SchoolId\" IS NULL AND \"IsActive\" = 1");

    // هر مکتب برای هر منطقه فقط یک الگوی اختصاصی فعال داشته باشد.
    entity.HasIndex(t => new { t.SchoolId, t.ClimateZone })
        .IsUnique()
        .HasFilter("\"SchoolId\" IS NOT NULL AND \"IsActive\" = 1");

    entity.HasIndex(t => t.SchoolId);
});

        // Students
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

            entity.Property(s => s.FoundationNumber)
                .HasMaxLength(100);

            entity.Property(s => s.GuardianName)
                .HasMaxLength(150);

            entity.Property(s => s.GuardianPhone)
                .HasMaxLength(50);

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

        // Curriculum Plans
        modelBuilder.Entity<CurriculumPlan>(entity =>
        {
            entity.ToTable("CurriculumPlans");

            entity.HasKey(c => c.Id);

            entity.Property(c => c.Name)
                .HasMaxLength(200)
                .IsRequired();

            entity.Property(c => c.EffectiveFromAcademicYear)
                .HasMaxLength(50)
                .IsRequired();

            entity.Property(c => c.CreatedAtUtc)
                .IsRequired();

            entity.Property(c => c.IsActive)
                .IsRequired();

            entity.HasIndex(c => c.EffectiveFromAcademicYear);
        });

        // Subjects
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

        // Grade Subjects
        modelBuilder.Entity<GradeSubject>(entity =>
        {
            entity.ToTable("GradeSubjects");

            entity.HasKey(gs => gs.Id);

            entity.Property(gs => gs.GradeNumber)
                .IsRequired();

            entity.Property(gs => gs.WeeklyHours)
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
            }).IsUnique();
        });

        // Academic Years
        modelBuilder.Entity<AcademicYear>(entity =>
        {
            entity.ToTable("AcademicYears");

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
            }).IsUnique();

            // در هر مکتب فقط یک سال تعلیمی فعال مجاز است.
            entity.HasIndex(a => a.SchoolId)
                .IsUnique()
                .HasDatabaseName("UX_AcademicYears_OneActivePerSchool")
                .HasFilter("\"Status\" = 2");
        });

        // Academic Year Status History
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

        // Academic Calendar Templates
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

            // ارتباط با مکتب؛ حذف مکتب دارای الگوی تقویم ممنوع است.
            entity.HasOne<School>()
                .WithMany()
                .HasForeignKey(t => t.SchoolId)
                .OnDelete(DeleteBehavior.Restrict);

            // در هر منطقه فقط یک الگوی عمومی فعال مجاز است.
            entity.HasIndex(t => t.ClimateZone)
                .IsUnique()
                .HasFilter("\"SchoolId\" IS NULL AND \"IsActive\" = 1");

            // برای هر مکتب و منطقه فقط یک الگوی اختصاصی فعال مجاز است.
            entity.HasIndex(t => new
            {
                t.SchoolId,
                t.ClimateZone
            })
                .IsUnique()
                .HasFilter("\"SchoolId\" IS NOT NULL AND \"IsActive\" = 1");

            entity.HasIndex(t => t.SchoolId);
        });

        // Grades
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

        // Class Sections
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

            entity.HasOne<Grade>()
                .WithMany()
                .HasForeignKey(c => c.GradeId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasIndex(c => new
            {
                c.AcademicYearId,
                c.GradeId,
                c.Name
            }).IsUnique();
        });

        // Student Enrollments
        modelBuilder.Entity<StudentEnrollment>(entity =>
        {
            entity.ToTable("StudentEnrollments");

            entity.HasKey(e => e.Id);

            entity.Property(e => e.EnrolledAtUtc)
                .IsRequired();

            entity.Property(e => e.EndedAtUtc)
                .IsRequired(false);

            entity.Property(e => e.Status)
                .IsRequired();

            entity.HasOne<Student>()
                .WithMany()
                .HasForeignKey(e => e.StudentId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne<ClassSection>()
                .WithMany()
                .HasForeignKey(e => e.ClassSectionId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasIndex(e => e.StudentId);

            entity.HasIndex(e => e.ClassSectionId);

            // هر شاگرد فقط یک ثبت‌نام فعال داشته باشد.
            entity.HasIndex(e => e.StudentId)
                .IsUnique()
                .HasFilter("\"Status\" = 1");
        });
    }
}