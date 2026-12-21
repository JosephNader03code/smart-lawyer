using Microsoft.EntityFrameworkCore;
using SmartLawyer.Infrastructure.Persistence.Entities;

namespace SmartLawyer.Infrastructure.Tenancy;

public sealed class AdminOptions
{
    public const string Section = "Admin";

    /// <summary>أرقام حسابات الأدمن في Supabase (مش الإيميل، عشان التسجيل من غير تأكيد إيميل مايسمحش بانتحال الصفة).</summary>
    public List<Guid> UserIds { get; set; } = [];

    public bool IsAdmin(Guid? userId) => userId is { } id && UserIds.Contains(id);
}

public sealed record AdminUserView(Guid UserId, string Email, string Status, DateTimeOffset CreatedAt, DateTimeOffset? StatusChangedAt, bool IsAdmin);

public sealed class AccountNotFoundException() : Exception("الحساب مش موجود.");

public sealed class CannotChangeAdminException() : Exception("ماينفعش توقف حساب أدمن.");

/// <summary>عمليات لوحة الأدمن: عرض كل الحسابات، وتغيير حالتها، وفتح أو قفل التسجيل.</summary>
public sealed class AdminService(TenantDbContextFactory factory, AccountService accounts, AdminOptions admins, TimeProvider clock)
{
    public async Task<IReadOnlyList<AdminUserView>> ListUsersAsync(CancellationToken ct = default)
    {
        await using var db = factory.Create(null);
        var rows = await db.Memberships.AsNoTracking()
            .OrderBy(m => m.Status == AccountStatus.Pending ? 0 : 1).ThenByDescending(m => m.CreatedAt)
            .ToListAsync(ct);
        return rows.Select(m => new AdminUserView(m.UserId, m.Email, m.Status.ToString(), m.CreatedAt, m.StatusChangedAt, admins.IsAdmin(m.UserId))).ToList();
    }

    public async Task<AdminUserView> SetStatusAsync(Guid userId, AccountStatus status, CancellationToken ct = default)
    {
        if (admins.IsAdmin(userId) && status != AccountStatus.Active)
        {
            throw new CannotChangeAdminException();
        }
        await using var db = factory.Create(null);
        var m = await db.Memberships.FirstOrDefaultAsync(x => x.UserId == userId, ct) ?? throw new AccountNotFoundException();
        m.Status = status;
        m.StatusChangedAt = clock.GetUtcNow();
        await db.SaveChangesAsync(ct);
        return new AdminUserView(m.UserId, m.Email, m.Status.ToString(), m.CreatedAt, m.StatusChangedAt, false);
    }

    public Task<bool> AreSignupsOpenAsync(CancellationToken ct = default) => accounts.AreSignupsOpenAsync(ct);

    public async Task SetSignupsOpenAsync(bool open, CancellationToken ct = default)
    {
        await using var db = factory.Create(null);
        var s = await db.PlatformSettings.FirstOrDefaultAsync(x => x.Key == PlatformSetting.SignupsOpen, ct);
        if (s is null)
        {
            db.PlatformSettings.Add(new PlatformSetting { Key = PlatformSetting.SignupsOpen, Value = open ? "true" : "false", UpdatedAt = clock.GetUtcNow() });
        }
        else
        {
            s.Value = open ? "true" : "false";
            s.UpdatedAt = clock.GetUtcNow();
        }
        await db.SaveChangesAsync(ct);
    }
}
