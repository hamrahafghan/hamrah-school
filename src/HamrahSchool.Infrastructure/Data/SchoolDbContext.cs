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

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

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
    }
}
