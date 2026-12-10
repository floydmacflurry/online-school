using Microsoft.EntityFrameworkCore;
using OnlineSchool.Data;
using OnlineSchool.Models;

namespace OnlineSchool.Services;

public static class DatabaseSeeder
{
    public static void Initialize(string? databasePath = null)
    {
        using var db = DatabaseFactory.Create(databasePath);
        db.Database.EnsureCreated();
        if (db.Users.Any()) return;

        var admin = NewUser("Александр Смирнов", "admin@onlineschool.ru", "Demo123!", UserRole.Administrator);
        var teachers = new[]
        {
            NewUser("Мария Иванова", "teacher@onlineschool.ru", "Demo123!", UserRole.Teacher),
            NewUser("Дмитрий Волков", "teacher2@onlineschool.ru", "Demo123!", UserRole.Teacher)
        };
        var students = new[]
        {
            NewUser("Анна Петрова", "student@onlineschool.ru", "Demo123!", UserRole.Student),
            NewUser("Илья Кузнецов", "student2@onlineschool.ru", "Demo123!", UserRole.Student),
            NewUser("София Морозова", "student3@onlineschool.ru", "Demo123!", UserRole.Student)
        };
        db.Users.AddRange(new[] { admin, teachers[0], teachers[1] }.Concat(students));
        db.SaveChanges();

        var courseData = new (string Title, string Category, string Description, int Teacher)[]
        {
            ("C# с нуля до первых проектов", "Разработка", "Освойте основы C# и создайте свое первое приложение.", 0),
            ("Веб-разработка на ASP.NET Core", "Разработка", "Создайте современный веб-сервис и разверните его.", 0),
            ("Основы UI/UX-дизайна", "Дизайн", "Научитесь проектировать понятные цифровые продукты.", 1),
            ("Python для анализа данных", "Аналитика", "Работа с данными, графиками и библиотекой pandas.", 1),
            ("Английский для IT-специалистов", "Языки", "Практический английский для работы в команде.", 0)
        };
        var courses = new List<Course>();
        foreach (var item in courseData)
        {
            var course = new Course { Title = item.Title, Category = item.Category, Description = item.Description, TeacherId = teachers[item.Teacher].Id };
            for (var i = 1; i <= 4; i++)
                course.Lessons.Add(new Lesson { OrderNumber = i, Title = new[] { "Знакомство с темой", "Ключевые понятия", "Практика", "Итоги и следующий шаг" }[i - 1], Description = $"Урок {i} курса «{item.Title}»", Content = $"В этом уроке вы познакомитесь с разделом «{item.Title}».\n\nРазберите основные идеи, выполните небольшое упражнение и запишите, что нового вы узнали. Практика помогает закрепить материал и подготовиться к следующему шагу." });
            courses.Add(course);
        }
        db.Courses.AddRange(courses);
        db.SaveChanges();
        db.Enrollments.AddRange(new Enrollment { StudentId = students[0].Id, CourseId = courses[0].Id }, new Enrollment { StudentId = students[0].Id, CourseId = courses[2].Id }, new Enrollment { StudentId = students[1].Id, CourseId = courses[1].Id }, new Enrollment { StudentId = students[2].Id, CourseId = courses[3].Id });
        db.SaveChanges();
        db.LessonProgresses.Add(new LessonProgress
        {
            StudentId = students[0].Id,
            LessonId = courses[0].Lessons.OrderBy(l => l.OrderNumber).First().Id,
            IsCompleted = true,
            CompletedAt = DateTime.UtcNow
        });
        db.SaveChanges();
    }

    private static User NewUser(string name, string email, string password, UserRole role) =>
        new() { FullName = name, Email = email, PasswordHash = PasswordService.Hash(password), Role = role };
}
