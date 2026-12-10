using System.Net.Mail;
using Microsoft.EntityFrameworkCore;
using OnlineSchool.Data;
using OnlineSchool.Models;

namespace OnlineSchool.Services;

public sealed class ProfileService(string? databasePath = null)
{
    public async Task<User> UpdateAsync(User actor, string fullName, string email, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(fullName) || fullName.Trim().Length > 120)
            throw new InvalidOperationException("Введите имя (не более 120 символов).");
        if (string.IsNullOrWhiteSpace(email)) throw new InvalidOperationException("Введите адрес электронной почты.");
        if (email.Trim().Length > 180) throw new InvalidOperationException("Почта не должна быть длиннее 180 символов.");
        try
        {
            if (new MailAddress(email.Trim()).Address != email.Trim()) throw new InvalidOperationException("Введите корректный адрес электронной почты.");
        }
        catch (FormatException) { throw new InvalidOperationException("Введите корректный адрес электронной почты."); }

        await using var db = DatabaseFactory.Create(databasePath);
        var user = await db.Users.SingleOrDefaultAsync(u => u.Id == actor.Id, cancellationToken)
            ?? throw new InvalidOperationException("Аккаунт не найден.");
        var normalizedEmail = email.Trim().ToLowerInvariant();
        if (await db.Users.AnyAsync(u => u.Id != actor.Id && u.Email == normalizedEmail, cancellationToken))
            throw new InvalidOperationException("Эта почта уже используется.");
        user.FullName = fullName.Trim();
        user.Email = normalizedEmail;
        await db.SaveChangesAsync(cancellationToken);
        return user;
    }
}
