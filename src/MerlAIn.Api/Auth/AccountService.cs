using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using MerlAIn.Api.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace MerlAIn.Api.Auth;

/// <summary>The account behind a live session, with the session's key and expiry.</summary>
public sealed record SessionAccount(Account Account, string TokenHash, DateTime ExpiresAt);

/// <summary>The single local account and its server-side sessions (ADR 0002).</summary>
public sealed class AccountService(MerlAInDbContext db, IOptions<AuthOptions> options, TimeProvider clock)
{
    public const string LocalProvider = "local";
    public const int MinimumPasswordLength = 10;

    private static readonly PasswordHasher<Account> Hasher = new(
        Microsoft.Extensions.Options.Options.Create(new PasswordHasherOptions { IterationCount = 220_000 }));

    public Task<bool> AccountExistsAsync(CancellationToken ct = default) => db.Accounts.AnyAsync(ct);

    /// <summary>One-time setup; fails when an account already exists.</summary>
    public async Task SetupAsync(string username, string password, CancellationToken ct = default)
    {
        if (await AccountExistsAsync(ct))
        {
            throw new InvalidOperationException("Un compte existe déjà ; utilisez --admin-reset pour changer le mot de passe.");
        }

        ValidatePassword(password);
        var name = username.Trim();
        if (name.Length == 0)
        {
            throw new InvalidOperationException("Le nom d'utilisateur est vide.");
        }

        var account = new Account
        {
            Id = Guid.NewGuid(),
            Provider = LocalProvider,
            Subject = name.ToLowerInvariant(),
            Username = name,
            CreatedAt = clock.GetUtcNow().UtcDateTime,
        };
        account.PasswordHash = Hasher.HashPassword(account, password);
        db.Accounts.Add(account);
        await db.SaveChangesAsync(ct);
    }

    /// <summary>Changes the password and revokes every session.</summary>
    public async Task ResetPasswordAsync(string password, CancellationToken ct = default)
    {
        var account = await db.Accounts.FirstOrDefaultAsync(ct)
            ?? throw new InvalidOperationException("Aucun compte ; utilisez --admin-setup.");
        ValidatePassword(password);
        account.PasswordHash = Hasher.HashPassword(account, password);
        db.Sessions.RemoveRange(db.Sessions.Where(s => s.AccountId == account.Id));
        await db.SaveChangesAsync(ct);
    }

    /// <summary>Returns a new session token, or null when the credentials are wrong.</summary>
    public async Task<string?> SignInAsync(string username, string password, CancellationToken ct = default)
    {
        var subject = username.Trim().ToLowerInvariant();
        var account = await db.Accounts.FirstOrDefaultAsync(a => a.Provider == LocalProvider && a.Subject == subject, ct);
        if (account is null)
        {
            return null;
        }

        var result = Hasher.VerifyHashedPassword(account, account.PasswordHash, password);
        if (result == PasswordVerificationResult.Failed)
        {
            return null;
        }

        if (result == PasswordVerificationResult.SuccessRehashNeeded)
        {
            account.PasswordHash = Hasher.HashPassword(account, password);
        }

        var now = clock.GetUtcNow().UtcDateTime;
        var token = Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32));
        db.Sessions.RemoveRange(db.Sessions.Where(s => s.ExpiresAt <= now));
        db.Sessions.Add(new LoginSession
        {
            TokenHash = HashToken(token),
            AccountId = account.Id,
            CreatedAt = now,
            ExpiresAt = now.AddDays(options.Value.SessionDays),
        });
        await db.SaveChangesAsync(ct);
        return token;
    }

    public async Task<SessionAccount?> FindBySessionAsync(string token, CancellationToken ct = default)
    {
        var hash = HashToken(token);
        var now = clock.GetUtcNow().UtcDateTime;
        return await db.Sessions
            .Where(s => s.TokenHash == hash && s.ExpiresAt > now)
            .Join(db.Accounts, s => s.AccountId, a => a.Id, (s, a) => new SessionAccount(a, s.TokenHash, s.ExpiresAt))
            .FirstOrDefaultAsync(ct);
    }

    public async Task RevokeAsync(string token, CancellationToken ct = default)
    {
        var hash = HashToken(token);
        await db.Sessions.Where(s => s.TokenHash == hash).ExecuteDeleteAsync(ct);
    }

    private static string HashToken(string token) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

    private static void ValidatePassword(string password)
    {
        if (password.Length < MinimumPasswordLength)
        {
            throw new InvalidOperationException($"Le mot de passe doit contenir au moins {MinimumPasswordLength} caractères.");
        }
    }
}
