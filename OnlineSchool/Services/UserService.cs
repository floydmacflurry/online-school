using System.Net.Mail;
using Microsoft.EntityFrameworkCore;
using OnlineSchool.Data;
using OnlineSchool.Models;

namespace OnlineSchool.Services;

public sealed class UserService(string? databasePath = null)
{
    public async Task<List<User>> GetAllAsync(User actor, CancellationToken cancellationToken = default)
    {
        EnsureAdministrator(actor);
        await using var db = DatabaseFactory.Create(databasePath);
        return await db.Users.AsNoTracking().OrderBy(u => u.Role).ThenBy(u => u.FullName).ToListAsync(cancellationToken);
    }

    public async Task<int> SaveAsync(User actor, int? userId, string name, string email, string password, UserRole role,
        CancellationToken cancellationToken = default)
    {
        EnsureAdministrator(actor);
        if (string.IsNullOrWhiteSpace(name) || name.Trim().Length > 120)
            throw new InvalidOperationException("Введите имя (не более 120 символов).");
        if (!IsValidEmail(email)) throw new InvalidOperationException("Введите корректный адрес электронной почты.");
        if (email.Trim().Length > 180) throw new InvalidOperationException("Почта не должна быть длиннее 180 символов.");
        if (userId is null && (string.IsNullOrWhiteSpace(password) || password.Length < 8))
            throw new InvalidOperationException("Пароль нового пользователя должен содержать не менее 8 символов.");

        await using var db = DatabaseFactory.Create(databasePath);
        var normalizedEmail = email.Trim().ToLowerInvariant();
        if (await db.Users.AnyAsync(u => u.Email == normalizedEmail && u.Id != (userId ?? 0), cancellationToken))
            throw new InvalidOperationException("Эта почта уже используется.");

        User user;
        if (userId is null)
        {
            user = new User { PasswordHash = PasswordService.Hash(password), Role = role };
            db.Users.Add(user);
        }
        else
        {
            user = await db.Users.SingleOrDefaultAsync(u => u.Id == userId.Value, cancellationToken)
                ?? throw new InvalidOperationException("Пользователь не найден.");
            if (user.Id == actor.Id && role != UserRole.Administrator)
                throw new InvalidOperationException("Нельзя изменить собственную роль администратора.");
            if (user.Role == UserRole.Teacher && role != UserRole.Teacher && await db.Courses.AnyAsync(c => c.TeacherId == user.Id, cancellationToken))
                throw new InvalidOperationException("Сначала переназначьте или удалите курсы этого преподавателя.");
            if (user.Role == UserRole.Student && role != UserRole.Student &&
                (await db.Enrollments.AnyAsync(e => e.StudentId == user.Id, cancellationToken) ||
                 await db.LessonProgresses.AnyAsync(p => p.StudentId == user.Id, cancellationToken)))
                throw new InvalidOperationException("Нельзя изменить роль ученика, пока у него есть история обучения.");
            user.Role = role;
        }
        user.FullName = name.Trim();
        user.Email = normalizedEmail;
        await db.SaveChangesAsync(cancellationToken);
        return user.Id;
    }

    public async Task DeleteAsync(User actor, int userId, CancellationToken cancellationToken = default)
    {
        EnsureAdministrator(actor);
        if (actor.Id == userId) throw new InvalidOperationException("Нельзя удалить текущий аккаунт.");
        await using var db = DatabaseFactory.Create(databasePath);
        var user = await db.Users.SingleOrDefaultAsync(u => u.Id == userId, cancellationToken)
            ?? throw new InvalidOperationException("Пользователь не найден.");
        if (user.Role == UserRole.Teacher && await db.Courses.AnyAsync(c => c.TeacherId == user.Id, cancellationToken))
            throw new InvalidOperationException("Сначала переназначьте курсы этого преподавателя.");
        var hasEnrollments = await db.Enrollments.AnyAsync(e => e.StudentId == userId, cancellationToken);
        var hasProgress = await db.LessonProgresses.AnyAsync(p => p.StudentId == userId, cancellationToken);
        if (hasEnrollments || hasProgress)
            throw new InvalidOperationException("У пользователя есть история обучения. Удаление заблокировано, чтобы сохранить данные.");
        db.Users.Remove(user);
        await db.SaveChangesAsync(cancellationToken);
    }

    private static void EnsureAdministrator(User actor)
    {
        if (actor.Role != UserRole.Administrator)
            throw new InvalidOperationException("Эта операция доступна только администратору.");
    }

    private static bool IsValidEmail(string email)
    {
        if (string.IsNullOrWhiteSpace(email)) return false;
        try { return new MailAddress(email.Trim()).Address == email.Trim(); }
        catch (FormatException) { return false; }
    }
}
