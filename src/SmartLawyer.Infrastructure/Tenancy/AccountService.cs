using Microsoft.EntityFrameworkCore;
using Npgsql;
using SmartLawyer.Infrastructure.Persistence.Entities;

namespace SmartLawyer.Infrastructure.Tenancy;

public sealed record AccountInfo(Guid OrganizationId, AccountStatus Status);

/// <summary>
/// بيرجّع مكتب المستخدم وحالة حسابه. أول مرة المستخدم يدخل بيتعمله مكتب خاص بيه وحساب جواه:
/// نشط لو التسجيل مفتوح، ومستني موافقة الأدمن لو مقفول. الأدمن دايماً نشط.
/// </summary>
public sealed class AccountService(TenantDbContextFactory factory)
{
    /// <summary>لو الإعداد مش موجود، التسجيل بيبقى مقفول (محتاج موافقة) كاختيار آمن.</summary>
    public const bool DefaultSignupsOpen = false;

    public async Task<AccountInfo> EnsureAccountAsync(Guid userId, string email, bool isAdmin = false, CancellationToken ct = default)
    {
        await using (var lookup = factory.Create(null))
        {
            var existing = await lookup.Memberships.AsNoTracking().FirstOrDefaultAsync(m => m.UserId == userId, ct);
            if (existing is not null)
            {
                // الأدمن مايتقفلش برّه حسابه بالغلط.
                return new AccountInfo(existing.OrganizationId, isAdmin ? AccountStatus.Active : existing.Status);
            }
        }

        var status = isAdmin || await AreSignupsOpenAsync(ct) ? AccountStatus.Active : AccountStatus.Pending;
        var newOrg = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;
        try
        {
            await using var db = factory.Create(newOrg);
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            db.Organizations.Add(new Organization { Id = newOrg, Name = $"مكتب {email}", CreatedAt = now });
            await db.SaveChangesAsync(ct);
            db.Users.Add(new AppUser { Id = userId, Email = email, Role = "owner" });
            db.Memberships.Add(new Membership
            {
                UserId = userId, OrganizationId = newOrg, Email = email, Status = status, CreatedAt = now, StatusChangedAt = now,
            });
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return new AccountInfo(newOrg, status);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            // طلبين أول مرة في نفس اللحظة: التاني بيلاقي اللي الأول عمله.
            await using var retry = factory.Create(null);
            var m = await retry.Memberships.AsNoTracking().SingleAsync(x => x.UserId == userId, ct);
            return new AccountInfo(m.OrganizationId, isAdmin ? AccountStatus.Active : m.Status);
        }
    }

    public async Task<bool> AreSignupsOpenAsync(CancellationToken ct = default)
    {
        await using var db = factory.Create(null);
        var value = await db.PlatformSettings.AsNoTracking()
            .Where(s => s.Key == PlatformSetting.SignupsOpen).Select(s => s.Value).FirstOrDefaultAsync(ct);
        return value is null ? DefaultSignupsOpen : value == "true";
    }
}
