using System.Net.Mail;
using Microsoft.EntityFrameworkCore;
using OnlineSchool.Data;
using OnlineSchool.Models;

namespace OnlineSchool.Services;

public sealed class AuthenticationService(string? databasePath = null)
{
    public async Task<User> LoginAsync(string email, string password, CancellationToken cancellationToken = default)
    {
        if (!IsValidEmail(email) || string.IsNullOrWhiteSpace(password))
            throw new InvalidOperationException("Введите корректную почту и пароль.");

        await using var db = DatabaseFactory.Create(databasePath);
        var normalizedEmail = email.Trim().ToLowerInvariant();
        var user = await db.Users.SingleOrDefaultAsync(x => x.Email == normalizedEmail, cancellationToken);
        if (user is null || !PasswordService.Verify(password, user.PasswordHash))
            throw new InvalidOperationException("Проверьте электронную почту и пароль.");

        return user;
    }

    public async Task<User> RegisterStudentAsync(string fullName, string email, string password, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(fullName) || fullName.Trim().Length > 120)
            throw new InvalidOperationException("Введите имя (не более 120 символов).");
        if (!IsValidEmail(email))
            throw new InvalidOperationException("Введите корректный адрес электронной почты.");
        if (email.Trim().Length > 180)
            throw new InvalidOperationException("Адрес электронной почты не должен быть длиннее 180 символов.");
        if (string.IsNullOrWhiteSpace(password) || password.Length < 8)
            throw new InvalidOperationException("Пароль должен содержать не менее 8 символов.");

        await using var db = DatabaseFactory.Create(databasePath);
        var normalizedEmail = email.Trim().ToLowerInvariant();
        if (await db.Users.AnyAsync(x => x.Email == normalizedEmail, cancellationToken))
            throw new InvalidOperationException("Пользователь с такой почтой уже зарегистрирован.");

        var user = new User
        {
            FullName = fullName.Trim(),
            Email = normalizedEmail,
            PasswordHash = PasswordService.Hash(password),
            Role = UserRole.Student
        };
        db.Users.Add(user);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return user;
        }
        catch (DbUpdateException)
        {
            throw new InvalidOperationException("Пользователь с такой почтой уже зарегистрирован.");
        }
    }

    private static bool IsValidEmail(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return false;
        try { return new MailAddress(value.Trim()).Address == value.Trim(); }
        catch (FormatException) { return false; }
    }
}
