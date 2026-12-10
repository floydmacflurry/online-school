using Microsoft.EntityFrameworkCore;
using OnlineSchool.Data;
using OnlineSchool.Models;
using OnlineSchool.Services;
using OnlineSchool.ViewModels;

var databasePath = Path.Combine(Path.GetTempPath(), $"online-school-tests-{Guid.NewGuid():N}.db");
var passed = 0;

void Check(bool condition, string name)
{
    if (!condition) throw new InvalidOperationException($"FAILED: {name}");
    passed++;
    Console.WriteLine($"PASS: {name}");
}

async Task ExpectFailure(Func<Task> action, string name)
{
    try
    {
        await action();
        throw new InvalidOperationException($"FAILED: {name} (operation unexpectedly succeeded)");
    }
    catch (InvalidOperationException ex) when (ex.Message.StartsWith("FAILED:", StringComparison.Ordinal))
    {
        throw;
    }
    catch (InvalidOperationException)
    {
        passed++;
        Console.WriteLine($"PASS: {name}");
    }
}

try
{
    DatabaseSeeder.Initialize(databasePath);
    DatabaseSeeder.Initialize(databasePath);
    await using (var db = DatabaseFactory.Create(databasePath))
    {
        Check(await db.Users.CountAsync() == 6, "Повторная инициализация не дублирует пользователей");
        Check(await db.Courses.CountAsync() == 5 && await db.Lessons.CountAsync() == 20, "Демо-каталог создаёт 5 курсов и 20 уроков");
        Check(await db.Enrollments.CountAsync() == 4 && await db.LessonProgresses.CountAsync() == 1, "Созданы демо-записи и пример прогресса");
    }

    var auth = new AuthenticationService(databasePath);
    var courseService = new CourseService(databasePath);
    var learning = new LearningService(databasePath);
    var users = new UserService(databasePath);
    var profile = new ProfileService(databasePath);
    var statistics = new StatisticsService(databasePath);

    var admin = await auth.LoginAsync("admin@onlineschool.ru", "Demo123!");
    var teacher = await auth.LoginAsync("teacher@onlineschool.ru", "Demo123!");
    var anotherTeacher = await auth.LoginAsync("teacher2@onlineschool.ru", "Demo123!");
    Check(admin.Role == UserRole.Administrator && teacher.Role == UserRole.Teacher && anotherTeacher.Role == UserRole.Teacher,
        "Демо-авторизация возвращает роли аккаунтов");
    await ExpectFailure(() => auth.LoginAsync("student@onlineschool.ru", "wrong"), "Неверный пароль отклоняется");
    await ExpectFailure(() => auth.LoginAsync("missing@onlineschool.ru", "Demo123!"), "Неизвестная почта отклоняется");
    await ExpectFailure(() => auth.LoginAsync("", ""), "Пустые поля входа отклоняются");

    var student = await auth.RegisterStudentAsync("Тестовый ученик", "test.student@onlineschool.local", "Student123!");
    Check(student.Role == UserRole.Student && PasswordService.Verify("Student123!", student.PasswordHash),
        "Регистрация создаёт ученика с проверяемым хешем пароля");
    Check(!student.PasswordHash.Contains("Student123!", StringComparison.Ordinal), "Пароль не хранится открытым текстом");
    await ExpectFailure(() => auth.RegisterStudentAsync("Повтор", "test.student@onlineschool.local", "Student123!"),
        "Регистрация с существующей почтой отклоняется");
    await ExpectFailure(() => auth.RegisterStudentAsync("", "bad-email", "short"), "Регистрация валидирует обязательные поля");
    await ExpectFailure(() => learning.EnrollAsync(teacher, 1), "Преподаватель не может записываться как ученик");

    var firstTeacherCourse = (await courseService.GetAllAsync()).First(c => c.TeacherId == teacher.Id);
    var otherTeacherCourse = (await courseService.GetAllAsync()).First(c => c.TeacherId == anotherTeacher.Id);
    await ExpectFailure(() => courseService.SaveCourseAsync(student, null, "Чужой курс", "Описание", "Тест"),
        "Ученик не может создавать курсы");
    await ExpectFailure(() => courseService.SaveCourseAsync(teacher, firstTeacherCourse.Id, "", "Описание", "Тест"),
        "Курс без названия не сохраняется");
    await ExpectFailure(() => courseService.SaveCourseAsync(teacher, otherTeacherCourse.Id, "Изменение", "Описание", "Тест"),
        "Преподаватель не меняет чужой курс");

    var newCourseId = await courseService.SaveCourseAsync(teacher, null, "Тестовый SQL курс", "Описание тестового курса", "Тесты");
    var updatedCourseId = await courseService.SaveCourseAsync(teacher, newCourseId, "Обновлённый тестовый курс", "Обновлённое описание", "Тестирование");
    Check(updatedCourseId == newCourseId, "Создание и редактирование курса сохраняют ту же запись");
    for (var order = 1; order <= 4; order++)
        await courseService.SaveLessonAsync(teacher, newCourseId, null, $"Тестовый урок {order}", "Краткое описание", "Материал урока", order);
    await ExpectFailure(() => courseService.SaveLessonAsync(teacher, newCourseId, null, "Дубль порядка", "Описание", "Материал", 1),
        "В одном курсе нельзя повторить номер урока");
    await ExpectFailure(() => courseService.SaveLessonAsync(teacher, newCourseId, null, "", "Описание", "", 5),
        "Урок без обязательных данных не сохраняется");

    var lessons = (await courseService.GetAllAsync()).Single(c => c.Id == newCourseId).Lessons.OrderBy(l => l.OrderNumber).ToList();
    Check(lessons.Count == 4 && lessons[0].OrderNumber == 1 && lessons[3].OrderNumber == 4, "Уроки курса загружаются по порядку");
    Check(!await learning.CanReadLessonAsync(student, newCourseId, lessons[0].Id), "Ученик не открывает урок до записи на курс");
    Check(await learning.EnrollAsync(student, newCourseId), "Ученик записывается на существующий курс");
    Check(!await learning.EnrollAsync(student, newCourseId), "Повторная запись ученика отклоняется без дубликата");
    await ExpectFailure(() => learning.EnrollAsync(student, int.MaxValue), "Запись на несуществующий курс отклоняется");
    Check(await learning.CanReadLessonAsync(student, newCourseId, lessons[0].Id), "Записанный ученик открывает материал урока");
    Check(await learning.CompleteLessonAsync(student, newCourseId, lessons[0].Id), "Первое завершение урока сохраняется");
    Check(!await learning.CompleteLessonAsync(student, newCourseId, lessons[0].Id), "Повторное завершение не создаёт дубликат");
    Check(await learning.GetCourseProgressAsync(student, newCourseId) == 25, "Один из четырёх уроков даёт прогресс 25%");
    foreach (var lesson in lessons.Skip(1)) await learning.CompleteLessonAsync(student, newCourseId, lesson.Id);
    Check(await learning.GetCourseProgressAsync(student, newCourseId) == 100, "Завершение всех уроков даёт прогресс 100%");
    var studentRows = await learning.GetTeacherStudentsAsync(teacher, newCourseId);
    Check(studentRows.Any(x => x.Contains("100%", StringComparison.Ordinal)), "Преподаватель видит прогресс записанного ученика");
    await ExpectFailure(() => learning.GetTeacherStudentsAsync(anotherTeacher, newCourseId), "Преподаватель не видит учеников чужого курса");
    await ExpectFailure(() => courseService.DeleteLessonAsync(teacher, newCourseId, lessons[0].Id), "Урок с историей обучения нельзя удалить");
    await ExpectFailure(() => courseService.DeleteCourseAsync(teacher, newCourseId), "Курс с записями учеников нельзя удалить");
    await ExpectFailure(() => users.DeleteAsync(admin, student.Id), "Пользователя с учебной историей нельзя удалить");

    var stats = await statistics.GetAsync(student);
    Check(stats.EnrolledCourses == 1 && stats.ProgressPercent == 100 && stats.CompletedLessons == 4,
        "Статистика ученика рассчитывается из записей и уроков SQLite");
    var changedProfile = await profile.UpdateAsync(student, "Новое имя ученика", "updated.student@onlineschool.local");
    Check(changedProfile.FullName == "Новое имя ученика" && changedProfile.Email == "updated.student@onlineschool.local",
        "Профиль обновляется и нормализует почту");
    await ExpectFailure(() => profile.UpdateAsync(changedProfile, "Повтор", "admin@onlineschool.ru"),
        "Профиль не может занять почту другого пользователя");

    var disposableId = await users.SaveAsync(admin, null, "Временный пользователь", "temporary@onlineschool.local", "Temporary123!", UserRole.Student);
    var disposable = await auth.LoginAsync("temporary@onlineschool.local", "Temporary123!");
    await users.SaveAsync(admin, disposableId, "Изменённый пользователь", "temporary@onlineschool.local", "", UserRole.Teacher);
    var changedUser = (await users.GetAllAsync(admin)).Single(u => u.Id == disposableId);
    Check(changedUser.FullName == "Изменённый пользователь" && changedUser.Role == UserRole.Teacher,
        "Администратор редактирует карточку и роль пользователя");
    await users.DeleteAsync(admin, disposable.Id);
    Check(!(await users.GetAllAsync(admin)).Any(u => u.Id == disposableId), "Администратор удаляет пользователя без истории");
    await ExpectFailure(() => users.DeleteAsync(teacher, admin.Id), "Преподаватель не управляет пользователями");
    await ExpectFailure(() => users.DeleteAsync(admin, admin.Id), "Администратор не удаляет собственную учётную запись");

    var disposableCourseId = await courseService.SaveCourseAsync(admin, null, "Курс без истории", "Для проверки удаления", "Тесты");
    var disposableLessonId = await courseService.SaveLessonAsync(admin, disposableCourseId, null, "Урок для удаления", "Описание", "Материал", 1);
    await courseService.DeleteLessonAsync(admin, disposableCourseId, disposableLessonId);
    await courseService.DeleteCourseAsync(admin, disposableCourseId);
    await ExpectFailure(() => courseService.DeleteCourseAsync(admin, int.MaxValue), "Удаление несуществующего курса выдаёт ожидаемую ошибку");
    Check(!(await courseService.GetAllAsync()).Any(c => c.Id == disposableCourseId), "Администратор удаляет курс без учебной истории");

    var studentVm = new MainViewModel(databasePath) { Email = "updated.student@onlineschool.local", Password = "Student123!" };
    await studentVm.AuthenticateCommand.ExecuteAsync(null);
    Check(studentVm.IsAuthenticated && studentVm.RoleDisplay == "Ученик", "MVVM-команда входа открывает кабинет ученика");
    studentVm.SearchText = "Обновлённый тестовый курс";
    await studentVm.ShowCatalogCommand.ExecuteAsync(null);
    Check(studentVm.VisibleCourses.Count == 1, "Команда каталога применяет поиск по курсам");
    await studentVm.OpenCourseCommand.ExecuteAsync(studentVm.VisibleCourses.Single());
    Check(studentVm.CourseProgressText == "Прогресс курса: 100%" && studentVm.SelectedLessons.All(l => l.ShowCompletedForCurrentStudent),
        "Страница курса показывает сохранённый прогресс и пройденные уроки");
    await studentVm.ShowMyCoursesCommand.ExecuteAsync(null);
    Check(studentVm.HasMyCourses && studentVm.StudentProgress == 100, "Кабинет ученика отображает активный курс и общий прогресс");
    studentVm.SignOutCommand.Execute(null);
    Check(!studentVm.IsAuthenticated, "Команда выхода очищает состояние сессии");

    var teacherVm = new MainViewModel(databasePath) { Email = "teacher@onlineschool.ru", Password = "Demo123!" };
    await teacherVm.AuthenticateCommand.ExecuteAsync(null);
    var teacherViewCourse = teacherVm.Courses.First(c => c.Id == newCourseId);
    await teacherVm.OpenCourseCommand.ExecuteAsync(teacherViewCourse);
    Check(teacherVm.HasTeacherProgress && teacherVm.TeacherProgress.Any(x => x.Contains("100%", StringComparison.Ordinal)),
        "Экран преподавателя показывает строку прогресса ученика");

    var adminVm = new MainViewModel(databasePath) { Email = "admin@onlineschool.ru", Password = "Demo123!" };
    await adminVm.AuthenticateCommand.ExecuteAsync(null);
    await adminVm.ShowAdminCommand.ExecuteAsync(null);
    Check(adminVm.IsAdmin && adminVm.VisibleUsers.Count == 7, "Команда администрирования открывает актуальный список пользователей");

    await using (var db = DatabaseFactory.Create(databasePath))
    {
        Check(await db.LessonProgresses.CountAsync(p => p.StudentId == student.Id) == 4, "История сохраняется после отказа в удалении");
        await db.Database.OpenConnectionAsync();
        await using var command = db.Database.GetDbConnection().CreateCommand();
        command.CommandText = "PRAGMA foreign_key_check";
        await using var reader = await command.ExecuteReaderAsync();
        Check(!await reader.ReadAsync(), "SQLite foreign_key_check не находит нарушений");
    }

    Console.WriteLine($"Все проверки завершены: {passed} пройдено.");
}
finally
{
    foreach (var suffix in new[] { "", "-shm", "-wal" })
    {
        var path = databasePath + suffix;
        if (File.Exists(path)) File.Delete(path);
    }
}
