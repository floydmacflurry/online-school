using Microsoft.EntityFrameworkCore;
using OnlineSchool.Data;
using OnlineSchool.Models;

namespace OnlineSchool.Services;

public sealed class CourseService(string? databasePath = null)
{
    public async Task<List<Course>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        await using var db = DatabaseFactory.Create(databasePath);
        return await db.Courses.Include(c => c.Teacher).Include(c => c.Lessons)
            .Include(c => c.Enrollments)
            .AsNoTracking().OrderByDescending(c => c.CreatedAt).ToListAsync(cancellationToken);
    }

    public async Task<int> SaveCourseAsync(User actor, int? courseId, string title, string description, string category,
        int? teacherId = null, CancellationToken cancellationToken = default)
    {
        EnsureCanManageCourses(actor);
        ValidateCourse(title, description, category);
        await using var db = DatabaseFactory.Create(databasePath);
        Course course;
        if (courseId is null)
        {
            var ownerId = actor.Role == UserRole.Teacher ? actor.Id : teacherId ??
                await db.Users.Where(u => u.Role == UserRole.Teacher).Select(u => (int?)u.Id).FirstOrDefaultAsync(cancellationToken);
            if (ownerId is null || !await db.Users.AnyAsync(u => u.Id == ownerId && u.Role == UserRole.Teacher, cancellationToken))
                throw new InvalidOperationException("Выберите преподавателя для курса.");
            course = new Course { TeacherId = ownerId.Value };
            db.Courses.Add(course);
        }
        else
        {
            course = await db.Courses.SingleOrDefaultAsync(c => c.Id == courseId.Value, cancellationToken)
                ?? throw new InvalidOperationException("Курс не найден.");
            EnsureOwnsCourse(actor, course);
            if (actor.Role == UserRole.Administrator && teacherId is not null)
            {
                if (!await db.Users.AnyAsync(u => u.Id == teacherId && u.Role == UserRole.Teacher, cancellationToken))
                    throw new InvalidOperationException("Выберите существующего преподавателя.");
                course.TeacherId = teacherId.Value;
            }
        }
        course.Title = title.Trim();
        course.Description = description.Trim();
        course.Category = category.Trim();
        await db.SaveChangesAsync(cancellationToken);
        return course.Id;
    }

    public async Task DeleteCourseAsync(User actor, int courseId, CancellationToken cancellationToken = default)
    {
        EnsureCanManageCourses(actor);
        await using var db = DatabaseFactory.Create(databasePath);
        var course = await db.Courses.Include(c => c.Lessons).SingleOrDefaultAsync(c => c.Id == courseId, cancellationToken)
            ?? throw new InvalidOperationException("Курс не найден.");
        EnsureOwnsCourse(actor, course);
        var lessonIds = course.Lessons.Select(l => l.Id).ToArray();
        var hasEnrollments = await db.Enrollments.AnyAsync(e => e.CourseId == courseId, cancellationToken);
        var hasProgress = await db.LessonProgresses.AnyAsync(p => lessonIds.Contains(p.LessonId), cancellationToken);
        if (hasEnrollments || hasProgress)
            throw new InvalidOperationException("Курс содержит записи или историю обучения. Удаление заблокировано, чтобы сохранить данные учеников.");

        db.Courses.Remove(course);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<int> SaveLessonAsync(User actor, int courseId, int? lessonId, string title, string description,
        string content, int orderNumber, CancellationToken cancellationToken = default)
    {
        EnsureCanManageCourses(actor);
        if (string.IsNullOrWhiteSpace(title) || title.Trim().Length > 120 || string.IsNullOrWhiteSpace(content) || description.Trim().Length > 500)
            throw new InvalidOperationException("Укажите название (не более 120 символов), описание до 500 символов и материал урока.");
        if (orderNumber < 1) throw new InvalidOperationException("Порядок урока должен быть не меньше 1.");

        await using var db = DatabaseFactory.Create(databasePath);
        var course = await db.Courses.SingleOrDefaultAsync(c => c.Id == courseId, cancellationToken)
            ?? throw new InvalidOperationException("Курс не найден.");
        EnsureOwnsCourse(actor, course);
        Lesson lesson;
        if (lessonId is null)
        {
            lesson = new Lesson { CourseId = courseId };
            db.Lessons.Add(lesson);
        }
        else
        {
            lesson = await db.Lessons.SingleOrDefaultAsync(l => l.Id == lessonId.Value && l.CourseId == courseId, cancellationToken)
                ?? throw new InvalidOperationException("Урок не найден в выбранном курсе.");
        }
        if (await db.Lessons.AnyAsync(l => l.CourseId == courseId && l.OrderNumber == orderNumber && l.Id != lesson.Id, cancellationToken))
            throw new InvalidOperationException("В курсе уже есть урок с таким порядковым номером.");
        lesson.Title = title.Trim();
        lesson.Description = description.Trim();
        lesson.Content = content.Trim();
        lesson.OrderNumber = orderNumber;
        await db.SaveChangesAsync(cancellationToken);
        return lesson.Id;
    }

    public async Task DeleteLessonAsync(User actor, int courseId, int lessonId, CancellationToken cancellationToken = default)
    {
        EnsureCanManageCourses(actor);
        await using var db = DatabaseFactory.Create(databasePath);
        var course = await db.Courses.SingleOrDefaultAsync(c => c.Id == courseId, cancellationToken)
            ?? throw new InvalidOperationException("Курс не найден.");
        EnsureOwnsCourse(actor, course);
        var lesson = await db.Lessons.SingleOrDefaultAsync(l => l.Id == lessonId && l.CourseId == courseId, cancellationToken)
            ?? throw new InvalidOperationException("Урок не найден.");
        if (await db.LessonProgresses.AnyAsync(p => p.LessonId == lessonId, cancellationToken))
            throw new InvalidOperationException("Урок уже есть в истории обучения. Удаление заблокировано.");
        db.Lessons.Remove(lesson);
        var remainingLessons = await db.Lessons.Where(l => l.CourseId == courseId)
            .OrderBy(l => l.OrderNumber).ThenBy(l => l.Id).ToListAsync(cancellationToken);
        for (var index = 0; index < remainingLessons.Count; index++) remainingLessons[index].OrderNumber = index + 1;
        await db.SaveChangesAsync(cancellationToken);
    }

    public static void ValidateCourse(string title, string description, string category)
    {
        if (string.IsNullOrWhiteSpace(title) || title.Trim().Length > 120)
            throw new InvalidOperationException("Введите название курса (не более 120 символов).");
        if (string.IsNullOrWhiteSpace(description) || description.Trim().Length > 4000)
            throw new InvalidOperationException("Введите описание курса (не более 4000 символов).");
        if (string.IsNullOrWhiteSpace(category) || category.Trim().Length > 60)
            throw new InvalidOperationException("Введите категорию курса (не более 60 символов).");
    }

    private static void EnsureCanManageCourses(User actor)
    {
        if (actor.Role is not (UserRole.Teacher or UserRole.Administrator))
            throw new InvalidOperationException("У вас нет прав на управление курсами.");
    }

    private static void EnsureOwnsCourse(User actor, Course course)
    {
        if (actor.Role == UserRole.Teacher && course.TeacherId != actor.Id)
            throw new InvalidOperationException("Преподаватель может менять только собственные курсы.");
    }
}
