using System.Globalization;
using SmartLawyer.Api.Auth;
using SmartLawyer.Infrastructure;
using SmartLawyer.Infrastructure.CaseAnalysis;
using SmartLawyer.Infrastructure.Llm;
using SmartLawyer.Infrastructure.Persistence;
using SmartLawyer.Infrastructure.Persistence.Entities;
using SmartLawyer.Infrastructure.Research;
using SmartLawyer.Infrastructure.Search;
using SmartLawyer.Infrastructure.Tenancy;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddScoped<RequestTenantContext>();
builder.Services.AddScoped<ITenantContext>(sp => sp.GetRequiredService<RequestTenantContext>());

var supabase = builder.Configuration.GetSection(SupabaseOptions.Section).Get<SupabaseOptions>() ?? new SupabaseOptions();
builder.Services.AddSupabaseAuth(supabase);

var llmOptions = builder.Configuration.GetSection(LlmOptions.Section).Get<LlmOptions>() ?? new LlmOptions();
builder.Services.AddLlm(llmOptions);
builder.Services.AddSingleton(builder.Configuration.GetSection(QuotaOptions.Section).Get<QuotaOptions>() ?? new QuotaOptions());
builder.Services.AddSingleton(builder.Configuration.GetSection(AdminOptions.Section).Get<AdminOptions>() ?? new AdminOptions());
builder.Services.AddSingleton(builder.Configuration.GetSection(ResearchOptions.Section).Get<ResearchOptions>() ?? new ResearchOptions());

var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
builder.Services.AddCors(o => o.AddDefaultPolicy(p => p.WithOrigins(allowedOrigins).AllowAnyHeader().AllowAnyMethod()));

var connectionString = builder.Configuration.GetConnectionString("Default");
var hasDatabase = !string.IsNullOrWhiteSpace(connectionString);
if (hasDatabase)
{
    builder.Services.AddInfrastructure(connectionString!);
}

var app = builder.Build();

app.UseCors();
app.UseAuthentication();
if (hasDatabase)
{
    app.UseTenantResolution();
}
app.UseAuthorization();

app.MapGet("/health", () => Results.Ok(new { status = "ok" }));

if (hasDatabase)
{
    MapLegalEndpoints(app);
    MapAccountEndpoints(app);
    MapResearchEndpoints(app);
    MapCaseEndpoints(app);
    MapAdminEndpoints(app);
}
else
{
    app.Logger.LogWarning("ConnectionStrings:Default مش موجود؛ endpoints قاعدة البيانات مش متفعّلة.");
}

app.Run();

static void MapLegalEndpoints(WebApplication app)
{
    // بيانات قانونية عامة: متاحة من غير تسجيل دخول.
    var legal = app.MapGroup("/api/legal");

    legal.MapGet("/articles/search", async (string q, string? asOf, int? limit, LegalSearchService search, CancellationToken ct) =>
    {
        if (ValidateQuery(q) is { } invalid)
        {
            return invalid;
        }
        if (!TryParseDate(asOf, out var date))
        {
            return Results.BadRequest(new { error = "asOf لازم يكون بالشكل yyyy-MM-dd" });
        }
        return Results.Ok(await search.SearchArticlesAsync(q, date, limit ?? 10, ct));
    });

    legal.MapGet("/laws/{lawId:int}/articles/{number}", async (int lawId, string number, string? asOf, LegalSearchService search, CancellationToken ct) =>
    {
        if (!TryParseDate(asOf, out var date))
        {
            return Results.BadRequest(new { error = "asOf لازم يكون بالشكل yyyy-MM-dd" });
        }
        var article = await search.GetArticleAsync(lawId, number, date, ct);
        return article is null ? Results.NotFound() : Results.Ok(article);
    });

    legal.MapGet("/rulings/search", async (string q, int? yearFrom, int? yearTo, int? limit, LegalSearchService search, CancellationToken ct) =>
        ValidateQuery(q) ?? Results.Ok(await search.SearchRulingsAsync(q, yearFrom, yearTo, limit ?? 10, ct)));

    legal.MapGet("/rulings/{appealNumber:int}/{judicialYear:int}", async (int appealNumber, int judicialYear, Court? court, LegalSearchService search, CancellationToken ct) =>
    {
        var ruling = await search.GetRulingAsync(appealNumber, judicialYear, court ?? Court.Cassation, ct);
        return ruling is null ? Results.NotFound() : Results.Ok(ruling);
    });
}

static void MapAccountEndpoints(WebApplication app)
{
    app.MapGet("/api/me", (RequestTenantContext tenant) =>
        Results.Ok(new { tenant.UserId, tenant.Email, tenant.OrganizationId, Status = tenant.Status?.ToString(), tenant.IsAdmin }))
        .RequireAuthorization();

    // الأقسام الظاهرة: المستخدم بيشوفها عشان القائمة، والأدمن بيشوف كل حاجة.
    app.MapGet("/api/features", async (FeatureService features, CancellationToken ct) => Results.Ok(await features.ListAsync(ct)))
        .RequireAuthorization();

    // من غير تسجيل دخول: صفحة التسجيل بتعرض لو الحسابات الجديدة محتاجة موافقة.
    app.MapGet("/api/public/signup-status", async (AccountService accounts, CancellationToken ct) =>
        Results.Ok(new { signupsOpen = await accounts.AreSignupsOpenAsync(ct) }));
}

static void MapResearchEndpoints(WebApplication app)
{
    app.MapPost("/api/research/ask", async (AskRequest request, RequestTenantContext tenant, ResearchService research, CancellationToken ct) =>
    {
        var question = request.Question?.Trim() ?? "";
        if (question.Length is < 5 or > 1000)
        {
            return Results.BadRequest(new { error = "السؤال لازم يكون بين 5 و1000 حرف." });
        }
        try
        {
            var result = await research.AskAsync(tenant.UserId!.Value, question, ct);
            return Results.Ok(new
            {
                result.Answer.Answered,
                result.Answer.Text,
                result.Answer.Sources,
                result.Cached,
                result.RemainingToday,
            });
        }
        catch (QuotaExceededException ex)
        {
            return Results.Json(new { error = ex.Message }, statusCode: StatusCodes.Status429TooManyRequests);
        }
        catch (LlmUnavailableException ex)
        {
            app.Logger.LogWarning(ex, "مفيش مزوّد AI متاح");
            return Results.Json(new { error = "خدمة البحث مش متاحة دلوقتي. جرّب كمان شوية." },
                statusCode: StatusCodes.Status503ServiceUnavailable);
        }
    }).RequireAuthorization();
}

static void MapCaseEndpoints(WebApplication app)
{
    var cases = app.MapGroup("/api/cases").RequireAuthorization();

    cases.MapPost("/", async (CreateCaseRequest r, CaseAnalysisService svc, CancellationToken ct) =>
    {
        var title = r.Title?.Trim() ?? "";
        if (title.Length is < 3 or > 300)
        {
            return Results.BadRequest(new { error = "عنوان القضية لازم يكون بين 3 و300 حرف." });
        }
        return Results.Ok(await svc.CreateCaseAsync(title, r.Number, r.Type, r.Description, ct));
    });

    cases.MapGet("/", async (CaseAnalysisService svc, CancellationToken ct) => Results.Ok(await svc.ListCasesAsync(ct)));

    cases.MapGet("/{id:guid}/documents", (Guid id, CaseAnalysisService svc, CancellationToken ct) =>
        Handle(() => svc.ListDocumentsAsync(id, ct)));

    cases.MapPost("/{id:guid}/documents", async (Guid id, IFormFile file, RequestTenantContext tenant, CaseAnalysisService svc, CancellationToken ct) =>
    {
        if (file.Length > DocumentTextReader.MaxBytes)
        {
            return Results.BadRequest(new { error = "الملف أكبر من 4 ميجا." });
        }
        using var ms = new MemoryStream();
        await file.CopyToAsync(ms, ct);
        return await Handle(() => svc.AddDocumentAsync(tenant.UserId!.Value, id, file.FileName, ms.ToArray(), ct));
    }).DisableAntiforgery();

    cases.MapPost("/{id:guid}/documents/{documentId:guid}/reanalyze", (Guid id, Guid documentId, RequestTenantContext tenant, CaseAnalysisService svc, CancellationToken ct) =>
        Handle(() => svc.ReanalyzeAsync(tenant.UserId!.Value, id, documentId, ct)));

    cases.MapGet("/{id:guid}/timeline", (Guid id, CaseAnalysisService svc, CancellationToken ct) =>
        Handle(() => svc.GetTimelineAsync(id, ct)));

    cases.MapGet("/{id:guid}/contradictions", (Guid id, CaseAnalysisService svc, CancellationToken ct) =>
        Handle(() => svc.GetContradictionsAsync(id, ct)));
}

static void MapAdminEndpoints(WebApplication app)
{
    var admin = app.MapGroup("/api/admin").RequireAuthorization()
        .AddEndpointFilter(async (ctx, next) =>
            ctx.HttpContext.RequestServices.GetRequiredService<RequestTenantContext>().IsAdmin
                ? await next(ctx)
                : Results.Json(new { error = "الصفحة دي للأدمن بس." }, statusCode: StatusCodes.Status403Forbidden));

    admin.MapGet("/users", async (AdminService svc, CancellationToken ct) => Results.Ok(await svc.ListUsersAsync(ct)));

    admin.MapPut("/users/{userId:guid}/status", async (Guid userId, SetStatusRequest r, AdminService svc, CancellationToken ct) =>
    {
        if (!Enum.TryParse<AccountStatus>(r.Status, ignoreCase: true, out var status) || !Enum.IsDefined(status))
        {
            return Results.BadRequest(new { error = "الحالة لازم تكون Active أو Pending أو Disabled." });
        }
        try
        {
            return Results.Ok(await svc.SetStatusAsync(userId, status, ct));
        }
        catch (AccountNotFoundException)
        {
            return Results.NotFound(new { error = "الحساب مش موجود." });
        }
        catch (CannotChangeAdminException ex)
        {
            return Results.BadRequest(new { error = ex.Message });
        }
    });

    admin.MapPut("/features/{key}", async (string key, SetFeatureRequest r, FeatureService features, CancellationToken ct) =>
    {
        try
        {
            await features.SetVisibleAsync(key, r.Visible, ct);
            return Results.Ok(await features.ListAsync(ct));
        }
        catch (UnknownFeatureException ex)
        {
            return Results.NotFound(new { error = ex.Message });
        }
    });

    admin.MapGet("/settings", async (AdminService svc, CancellationToken ct) =>
        Results.Ok(new { signupsOpen = await svc.AreSignupsOpenAsync(ct) }));

    admin.MapPut("/settings", async (AdminSettingsRequest r, AdminService svc, CancellationToken ct) =>
    {
        await svc.SetSignupsOpenAsync(r.SignupsOpen, ct);
        return Results.Ok(new { signupsOpen = r.SignupsOpen });
    });
}

static async Task<IResult> Handle<T>(Func<Task<T>> action)
{
    try
    {
        return Results.Ok(await action());
    }
    catch (CaseNotFoundException)
    {
        return Results.NotFound(new { error = "القضية أو المستند مش موجود." });
    }
    catch (UnsupportedDocumentException ex)
    {
        return Results.BadRequest(new { error = ex.Message });
    }
}

static IResult? ValidateQuery(string q) =>
    q.Length > LegalSearchService.MaxQueryLength
        ? Results.BadRequest(new { error = $"السؤال أطول من {LegalSearchService.MaxQueryLength} حرف" })
        : null;

static bool TryParseDate(string? value, out DateOnly? date)
{
    date = null;
    if (string.IsNullOrWhiteSpace(value))
    {
        return true;
    }
    if (DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d))
    {
        date = d;
        return true;
    }
    return false;
}

public sealed record AskRequest(string? Question);

public sealed record CreateCaseRequest(string? Title, string? Number, string? Type, string? Description);

public sealed record SetStatusRequest(string? Status);

public sealed record AdminSettingsRequest(bool SignupsOpen);

public sealed record SetFeatureRequest(bool Visible);

// Exposed for integration tests (WebApplicationFactory).
public partial class Program;
