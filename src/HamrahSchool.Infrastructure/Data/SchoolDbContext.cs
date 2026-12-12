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
    public DbSet<Grade> Grades => Set<Grade>();
    public DbSet<ClassSection> ClassSections => Set<ClassSection>();
    public DbSet<StudentEnrollment> StudentEnrollments => Set<StudentEnrollment>();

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

            entity.Property(s => s.CreatedAtUtc)
                .IsRequired();

            entity.Property(s => s.IsActive)
                .IsRequired();

            entity.HasIndex(s => s.Name);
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

            entity.Property(a => a.CreatedAtUtc)
                .IsRequired();

            entity.Property(a => a.IsActive)
                .IsRequired();

            entity.HasOne<School>()
                .WithMany()
                .HasForeignKey(a => a.SchoolId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasIndex(a => new
            {
                a.SchoolId,
                a.Name
            }).IsUnique();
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