using Microsoft.EntityFrameworkCore;
using SmartLawyer.Infrastructure.Persistence.Entities;

namespace SmartLawyer.Infrastructure.Tenancy;

/// <summary>
/// قسم في المنصة الأدمن بيتحكم في ظهوره. Ready = شغال ببيانات حقيقية. القسم اللي مش جاهز، لو اتظهر،
/// بيعرض «تحت التطوير» بس، من غير أي بيانات وهمية.
/// </summary>
public sealed record Feature(string Key, string Name, bool Ready, bool DefaultVisible, string? ApiPrefix = null);

public static class FeatureCatalog
{
    public static readonly IReadOnlyList<Feature> All =
    [
        new("dashboard", "لوحة التحكم", Ready: true, DefaultVisible: true),
        new("case-analysis", "تحليل القضايا", Ready: true, DefaultVisible: true, ApiPrefix: "/api/cases"),
        new("research", "البحث القانوني", Ready: true, DefaultVisible: true, ApiPrefix: "/api/research"),
        new("timeline", "تحليل الخط الزمني", Ready: true, DefaultVisible: true, ApiPrefix: null),
        new("contradictions", "كاشف التناقضات", Ready: true, DefaultVisible: true, ApiPrefix: null),
        new("similar-cases", "القضايا المشابهة", Ready: false, DefaultVisible: false),
        new("strategy", "استراتيجية القضية", Ready: false, DefaultVisible: false),
        new("simulator", "محاكي المحاكمة", Ready: false, DefaultVisible: false),
        new("documents", "مركز المستندات", Ready: false, DefaultVisible: false),
        new("knowledge-base", "قاعدة معرفة المكتب", Ready: false, DefaultVisible: false),
        new("pricing", "باقات الاشتراك", Ready: false, DefaultVisible: false),
    ];

    public static Feature? Find(string key) => All.FirstOrDefault(f => f.Key == key);

    public static string SettingKey(string featureKey) => $"feature.{featureKey}";
}

public sealed record FeatureView(string Key, string Name, bool Ready, bool Visible);

public sealed class UnknownFeatureException(string key) : Exception($"مفيش قسم اسمه {key}.");

/// <summary>ظهور الأقسام للمستخدمين. أي قسم مالوش إعداد بياخد الافتراضي (الجاهز ظاهر، والباقي مخفي).</summary>
public sealed class FeatureService(TenantDbContextFactory factory, TimeProvider clock)
{
    public async Task<IReadOnlyList<FeatureView>> ListAsync(CancellationToken ct = default)
    {
        await using var db = factory.Create(null);
        var settings = await db.PlatformSettings.AsNoTracking()
            .Where(s => s.Key.StartsWith("feature."))
            .ToDictionaryAsync(s => s.Key, s => s.Value, ct);
        return FeatureCatalog.All.Select(f => new FeatureView(f.Key, f.Name, f.Ready,
            settings.TryGetValue(FeatureCatalog.SettingKey(f.Key), out var v) ? v == "true" : f.DefaultVisible)).ToList();
    }

    public async Task<bool> IsVisibleAsync(string featureKey, CancellationToken ct = default) =>
        (await ListAsync(ct)).FirstOrDefault(f => f.Key == featureKey)?.Visible ?? false;

    public async Task SetVisibleAsync(string featureKey, bool visible, CancellationToken ct = default)
    {
        if (FeatureCatalog.Find(featureKey) is null)
        {
            throw new UnknownFeatureException(featureKey);
        }
        await using var db = factory.Create(null);
        var key = FeatureCatalog.SettingKey(featureKey);
        var s = await db.PlatformSettings.FirstOrDefaultAsync(x => x.Key == key, ct);
        if (s is null)
        {
            db.PlatformSettings.Add(new PlatformSetting { Key = key, Value = visible ? "true" : "false", UpdatedAt = clock.GetUtcNow() });
        }
        else
        {
            s.Value = visible ? "true" : "false";
            s.UpdatedAt = clock.GetUtcNow();
        }
        await db.SaveChangesAsync(ct);
    }
}
