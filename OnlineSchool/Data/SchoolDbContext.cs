using Microsoft.EntityFrameworkCore;
using OnlineSchool.Models;

namespace OnlineSchool.Data;

public sealed class SchoolDbContext(DbContextOptions<SchoolDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();
    public DbSet<Course> Courses => Set<Course>();
    public DbSet<Lesson> Lessons => Set<Lesson>();
    public DbSet<Enrollment> Enrollments => Set<Enrollment>();
    public DbSet<LessonProgress> LessonProgresses => Set<LessonProgress>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<User>().HasIndex(x => x.Email).IsUnique();
        modelBuilder.Entity<Enrollment>().HasIndex(x => new { x.StudentId, x.CourseId }).IsUnique();
        modelBuilder.Entity<LessonProgress>().HasIndex(x => new { x.StudentId, x.LessonId }).IsUnique();
        modelBuilder.Entity<Course>().HasOne(x => x.Teacher).WithMany(x => x.Courses).HasForeignKey(x => x.TeacherId).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<Course>().Property(x => x.Title).HasMaxLength(120).IsRequired();
        modelBuilder.Entity<Course>().Property(x => x.Description).HasMaxLength(4000).IsRequired();
        modelBuilder.Entity<Course>().Property(x => x.Category).HasMaxLength(60).IsRequired();
        modelBuilder.Entity<User>().Property(x => x.Email).HasMaxLength(180).IsRequired();
        modelBuilder.Entity<User>().Property(x => x.FullName).HasMaxLength(120).IsRequired();
        modelBuilder.Entity<Lesson>().Property(x => x.Title).HasMaxLength(120).IsRequired();
        modelBuilder.Entity<Lesson>().Property(x => x.Description).HasMaxLength(500).IsRequired();
        modelBuilder.Entity<Lesson>().Property(x => x.Content).IsRequired();
    }
}

public static class DatabaseFactory
{
    public static string DatabasePath { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "OnlineSchool", "online-school.db");

    public static SchoolDbContext Create(string? databasePath = null)
    {
        var path = databasePath ?? DatabasePath;
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var options = new DbContextOptionsBuilder<SchoolDbContext>()
            .UseSqlite($"Data Source={path}")
            .Options;
        return new SchoolDbContext(options);
    }
}
