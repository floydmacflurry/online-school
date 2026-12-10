using Microsoft.EntityFrameworkCore;
using OnlineSchool.Data;
using OnlineSchool.Models;

namespace OnlineSchool.Services;

public sealed class LearningService(string? databasePath = null)
{
    public async Task<bool> EnrollAsync(User actor, int courseId, CancellationToken cancellationToken = default)
    {
        EnsureStudent(actor);
        await using var db = DatabaseFactory.Create(databasePath);
        if (!await db.Courses.AnyAsync(c => c.Id == courseId, cancellationToken))
            throw new InvalidOperationException("Курс не найден.");
        if (await db.Enrollments.AnyAsync(e => e.StudentId == actor.Id && e.CourseId == courseId, cancellationToken))
            return false;
        db.Enrollments.Add(new Enrollment { StudentId = actor.Id, CourseId = courseId });
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateException)
        {
            return false;
        }
    }

    public async Task<bool> CanReadLessonAsync(User actor, int courseId, int lessonId, CancellationToken cancellationToken = default)
    {
        await using var db = DatabaseFactory.Create(databasePath);
        if (!await db.Lessons.AnyAsync(l => l.Id == lessonId && l.CourseId == courseId, cancellationToken))
            throw new InvalidOperationException("Урок не найден.");
        if (actor.Role == UserRole.Student && !await db.Enrollments.AnyAsync(e => e.StudentId == actor.Id && e.CourseId == courseId, cancellationToken))
            return false;
        if (actor.Role == UserRole.Teacher && !await db.Courses.AnyAsync(c => c.Id == courseId && c.TeacherId == actor.Id, cancellationToken))
            return false;
        return true;
    }

    public async Task<bool> CompleteLessonAsync(User actor, int courseId, int lessonId, CancellationToken cancellationToken = default)
    {
        EnsureStudent(actor);
        await using var db = DatabaseFactory.Create(databasePath);
        if (!await db.Lessons.AnyAsync(l => l.Id == lessonId && l.CourseId == courseId, cancellationToken))
            throw new InvalidOperationException("Урок не найден в выбранном курсе.");
        if (!await db.Enrollments.AnyAsync(e => e.StudentId == actor.Id && e.CourseId == courseId, cancellationToken))
            throw new InvalidOperationException("Сначала запишитесь на курс.");
        var progress = await db.LessonProgresses.SingleOrDefaultAsync(p => p.StudentId == actor.Id && p.LessonId == lessonId, cancellationToken);
        if (progress?.IsCompleted == true) return false;
        if (progress is null)
            db.LessonProgresses.Add(new LessonProgress { StudentId = actor.Id, LessonId = lessonId, IsCompleted = true, CompletedAt = DateTime.UtcNow });
        else
        {
            progress.IsCompleted = true;
            progress.CompletedAt = DateTime.UtcNow;
        }
        await db.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<int> GetCourseProgressAsync(User actor, int courseId, CancellationToken cancellationToken = default)
    {
        EnsureStudent(actor);
        await using var db = DatabaseFactory.Create(databasePath);
        if (!await db.Enrollments.AnyAsync(e => e.StudentId == actor.Id && e.CourseId == courseId, cancellationToken)) return 0;
        var total = await db.Lessons.CountAsync(l => l.CourseId == courseId, cancellationToken);
        if (total == 0) return 0;
        var completed = await db.LessonProgresses.CountAsync(p => p.StudentId == actor.Id && p.IsCompleted && p.Lesson!.CourseId == courseId, cancellationToken);
        return (int)Math.Round(completed * 100.0 / total);
    }

    public async Task<HashSet<int>> GetCompletedLessonIdsAsync(User actor, int courseId, CancellationToken cancellationToken = default)
    {
        EnsureStudent(actor);
        await using var db = DatabaseFactory.Create(databasePath);
        var enrolled = await db.Enrollments.AnyAsync(e => e.StudentId == actor.Id && e.CourseId == courseId, cancellationToken);
        if (!enrolled) return [];
        return await db.LessonProgresses.Where(p => p.StudentId == actor.Id && p.IsCompleted && p.Lesson!.CourseId == courseId)
            .Select(p => p.LessonId).ToHashSetAsync(cancellationToken);
    }

    public async Task<Dictionary<int, int>> GetStudentCourseProgressAsync(User actor, CancellationToken cancellationToken = default)
    {
        EnsureStudent(actor);
        await using var db = DatabaseFactory.Create(databasePath);
        var enrolledCourseIds = await db.Enrollments.Where(e => e.StudentId == actor.Id)
            .Select(e => e.CourseId).ToListAsync(cancellationToken);
        var lessonCounts = await db.Lessons.Where(l => enrolledCourseIds.Contains(l.CourseId))
            .GroupBy(l => l.CourseId).Select(g => new { CourseId = g.Key, Count = g.Count() }).ToListAsync(cancellationToken);
        var completedCounts = await db.LessonProgresses.Where(p => p.StudentId == actor.Id && p.IsCompleted && enrolledCourseIds.Contains(p.Lesson!.CourseId))
            .GroupBy(p => p.Lesson!.CourseId).Select(g => new { CourseId = g.Key, Count = g.Count() }).ToListAsync(cancellationToken);
        return lessonCounts.ToDictionary(x => x.CourseId, x =>
        {
            var completed = completedCounts.FirstOrDefault(c => c.CourseId == x.CourseId)?.Count ?? 0;
            return x.Count == 0 ? 0 : (int)Math.Round(completed * 100.0 / x.Count);
        });
    }

    public async Task<List<string>> GetTeacherStudentsAsync(User actor, int courseId, CancellationToken cancellationToken = default)
    {
        if (actor.Role is not (UserRole.Teacher or UserRole.Administrator))
            throw new InvalidOperationException("Недостаточно прав.");
        await using var db = DatabaseFactory.Create(databasePath);
        var course = await db.Courses.SingleOrDefaultAsync(c => c.Id == courseId, cancellationToken)
            ?? throw new InvalidOperationException("Курс не найден.");
        if (actor.Role == UserRole.Teacher && course.TeacherId != actor.Id)
            throw new InvalidOperationException("Можно просматривать учеников только своих курсов.");
        var students = await db.Enrollments.Where(e => e.CourseId == courseId)
            .Select(e => new { e.StudentId, e.Student!.FullName }).Distinct().ToListAsync(cancellationToken);
        var lessons = await db.Lessons.Where(l => l.CourseId == courseId).Select(l => l.Id).ToListAsync(cancellationToken);
        var progress = await db.LessonProgresses.Where(p => lessons.Contains(p.LessonId) && p.IsCompleted)
            .GroupBy(p => p.StudentId).Select(g => new { StudentId = g.Key, Count = g.Count() }).ToListAsync(cancellationToken);
        return students.Select(s =>
        {
            var complete = progress.FirstOrDefault(p => p.StudentId == s.StudentId)?.Count ?? 0;
            var percent = lessons.Count == 0 ? 0 : (int)Math.Round(complete * 100.0 / lessons.Count);
            return $"{s.FullName} — {percent}% ({complete}/{lessons.Count} уроков)";
        }).ToList();
    }

    public async Task<List<(DateTime Date, string Text)>> GetRecentActivitiesAsync(User actor, CancellationToken cancellationToken = default)
    {
        await using var db = DatabaseFactory.Create(databasePath);
        if (actor.Role == UserRole.Student)
        {
            var enrolled = await db.Enrollments.Include(e => e.Course).Where(e => e.StudentId == actor.Id).AsNoTracking().ToListAsync(cancellationToken);
            var completed = await db.LessonProgresses.Include(p => p.Lesson).Where(p => p.StudentId == actor.Id && p.IsCompleted).AsNoTracking().ToListAsync(cancellationToken);
            return enrolled.Select(e => (e.EnrolledAt, $"Вы записались на курс «{e.Course?.Title}»"))
                .Concat(completed.Select(p => (p.CompletedAt ?? DateTime.MinValue, $"Пройден урок «{p.Lesson?.Title}»")))
                .OrderByDescending(a => a.Item1).Take(4).ToList();
        }
        var courses = await db.Courses.Where(c => actor.Role == UserRole.Administrator || c.TeacherId == actor.Id)
            .AsNoTracking().OrderByDescending(c => c.CreatedAt).Take(4).ToListAsync(cancellationToken);
        return courses.Select(c => (c.CreatedAt, $"Курс «{c.Title}» доступен ученикам")).ToList();
    }

    public static void EnsureStudent(User actor)
    {
        if (actor.Role != UserRole.Student)
            throw new InvalidOperationException("Эта операция доступна только ученику.");
    }
}
