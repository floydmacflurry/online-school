using Microsoft.EntityFrameworkCore;
using OnlineSchool.Data;
using OnlineSchool.Models;

namespace OnlineSchool.Services;

public sealed record SchoolStatistics(int Users, int Teachers, int Students, int Courses, int Lessons,
    int OwnCourses, int OwnLessons, int TeacherStudents, int EnrolledCourses, int CompletedLessons, int ProgressPercent);

public sealed class StatisticsService(string? databasePath = null)
{
    public async Task<SchoolStatistics> GetAsync(User actor, CancellationToken cancellationToken = default)
    {
        await using var db = DatabaseFactory.Create(databasePath);
        var users = await db.Users.CountAsync(cancellationToken);
        var teachers = await db.Users.CountAsync(u => u.Role == UserRole.Teacher, cancellationToken);
        var students = await db.Users.CountAsync(u => u.Role == UserRole.Student, cancellationToken);
        var courses = await db.Courses.CountAsync(cancellationToken);
        var lessons = await db.Lessons.CountAsync(cancellationToken);
        var ownCourses = actor.Role == UserRole.Teacher ? await db.Courses.CountAsync(c => c.TeacherId == actor.Id, cancellationToken) : courses;
        var ownLessons = actor.Role == UserRole.Teacher ? await db.Lessons.CountAsync(l => l.Course!.TeacherId == actor.Id, cancellationToken) : lessons;
        var teacherStudents = actor.Role == UserRole.Teacher
            ? await db.Enrollments.Where(e => e.Course!.TeacherId == actor.Id).Select(e => e.StudentId).Distinct().CountAsync(cancellationToken)
            : 0;
        var enrolledCourseIds = actor.Role == UserRole.Student
            ? await db.Enrollments.Where(e => e.StudentId == actor.Id).Select(e => e.CourseId).ToListAsync(cancellationToken)
            : [];
        var enrolledCourses = enrolledCourseIds.Count;
        var studentLessonIds = enrolledCourseIds.Count == 0 ? [] : await db.Lessons.Where(l => enrolledCourseIds.Contains(l.CourseId)).Select(l => l.Id).ToListAsync(cancellationToken);
        var completedLessons = actor.Role == UserRole.Student
            ? await db.LessonProgresses.CountAsync(p => p.StudentId == actor.Id && p.IsCompleted, cancellationToken)
            : ownLessons;
        var completedInEnrolled = actor.Role == UserRole.Student
            ? await db.LessonProgresses.CountAsync(p => p.StudentId == actor.Id && p.IsCompleted && studentLessonIds.Contains(p.LessonId), cancellationToken)
            : 0;
        var progress = studentLessonIds.Count == 0 ? 0 : (int)Math.Round(completedInEnrolled * 100.0 / studentLessonIds.Count);
        return new SchoolStatistics(users, teachers, students, courses, lessons, ownCourses, ownLessons, teacherStudents,
            enrolledCourses, completedLessons, progress);
    }
}
