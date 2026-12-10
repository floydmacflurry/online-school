using System.ComponentModel.DataAnnotations.Schema;

namespace OnlineSchool.Models;

public enum UserRole { Administrator, Teacher, Student }

public sealed class User
{
    public int Id { get; set; }
    public string FullName { get; set; } = "";
    public string Email { get; set; } = "";
    public string PasswordHash { get; set; } = "";
    public UserRole Role { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public List<Course> Courses { get; set; } = [];
}

public sealed class Course
{
    public int Id { get; set; }
    public string Title { get; set; } = "";
    public string Description { get; set; } = "";
    public string Category { get; set; } = "";
    public int TeacherId { get; set; }
    public User? Teacher { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public List<Lesson> Lessons { get; set; } = [];
    public List<Enrollment> Enrollments { get; set; } = [];
    [NotMapped] public int StudentProgressPercent { get; set; }
}

public sealed class Lesson
{
    public int Id { get; set; }
    public int CourseId { get; set; }
    public Course? Course { get; set; }
    public string Title { get; set; } = "";
    public string Description { get; set; } = "";
    public string Content { get; set; } = "";
    public int OrderNumber { get; set; }
    [NotMapped] public bool IsCompleted { get; set; }
    [NotMapped] public bool CanCompleteForCurrentStudent { get; set; }
    [NotMapped] public bool ShowCompletedForCurrentStudent { get; set; }
}

public sealed class Enrollment
{
    public int Id { get; set; }
    public int StudentId { get; set; }
    public User? Student { get; set; }
    public int CourseId { get; set; }
    public Course? Course { get; set; }
    public DateTime EnrolledAt { get; set; } = DateTime.UtcNow;
}

public sealed class LessonProgress
{
    public int Id { get; set; }
    public int StudentId { get; set; }
    public User? Student { get; set; }
    public int LessonId { get; set; }
    public Lesson? Lesson { get; set; }
    public bool IsCompleted { get; set; }
    public DateTime? CompletedAt { get; set; }
}
