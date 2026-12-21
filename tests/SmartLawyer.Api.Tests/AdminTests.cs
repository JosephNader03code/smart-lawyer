using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using SmartLawyer.Infrastructure.Llm;

namespace SmartLawyer.Api.Tests;

public class AdminTests(DatabaseFixture fx) : IClassFixture<DatabaseFixture>
{
    private const string Secret = "test-secret-that-is-at-least-32-bytes-long!!";
    private static readonly Guid AdminId = Guid.NewGuid();

    private HttpClient Client() => new WebApplicationFactory<Program>().WithWebHostBuilder(b =>
    {
        b.UseSetting("ConnectionStrings:Default", fx.AppConnectionString);
        b.UseSetting("Supabase:Url", "https://test-project.supabase.co");
        b.UseSetting("Supabase:JwtSecret", Secret);
        b.UseSetting("Admin:UserIds:0", AdminId.ToString());
        b.ConfigureTestServices(s => s.AddSingleton<ILlmClient>(new FakeLlm()));
    }).CreateClient();

    private static string Token(Guid user, string email) => new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
    {
        Subject = new ClaimsIdentity([new Claim("sub", user.ToString()), new Claim("email", email)]),
        Issuer = "https://test-project.supabase.co/auth/v1",
        Audience = "authenticated",
        Expires = DateTime.UtcNow.AddMinutes(10),
        SigningCredentials = new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(Secret)), SecurityAlgorithms.HmacSha256),
    });

    private static Task<HttpResponseMessage> Send(HttpClient c, HttpMethod m, string url, string token, object? body = null)
    {
        var r = new HttpRequestMessage(m, url) { Content = body is null ? null : JsonContent.Create(body) };
        r.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return c.SendAsync(r);
    }

    [Fact]
    public async Task ClosedSignups_NewAccountIsPending_UntilAdminApproves_ThenAdminCanDisable()
    {
        var c = Client();
        var admin = Token(AdminId, "admin@t.local");
        Assert.Equal(HttpStatusCode.OK, (await Send(c, HttpMethod.Put, "/api/admin/settings", admin, new { signupsOpen = false })).StatusCode);

        var status = await c.GetFromJsonAsync<JsonElement>("/api/public/signup-status");
        Assert.False(status.GetProperty("signupsOpen").GetBoolean());

        var lawyerId = Guid.NewGuid();
        var lawyer = Token(lawyerId, "new-lawyer@t.local");

        // حساب جديد والتسجيل مقفول: مستني موافقة، ومايقدرش يستخدم حاجة غير /api/me.
        var me = await (await Send(c, HttpMethod.Get, "/api/me", lawyer)).Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Pending", me.GetProperty("status").GetString());
        var blocked = await Send(c, HttpMethod.Get, "/api/cases", lawyer);
        Assert.Equal(HttpStatusCode.Forbidden, blocked.StatusCode);
        Assert.Contains("موافقة", (await blocked.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("error").GetString());

        // الأدمن شايفه في أول القائمة ويوافق عليه.
        var users = await (await Send(c, HttpMethod.Get, "/api/admin/users", admin)).Content.ReadFromJsonAsync<JsonElement>();
        Assert.Contains(users.EnumerateArray(), u => u.GetProperty("email").GetString() == "new-lawyer@t.local" && u.GetProperty("status").GetString() == "Pending");
        Assert.Equal(HttpStatusCode.OK, (await Send(c, HttpMethod.Put, $"/api/admin/users/{lawyerId}/status", admin, new { status = "Active" })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Send(c, HttpMethod.Get, "/api/cases", lawyer)).StatusCode);

        // والأدمن يوقفه.
        Assert.Equal(HttpStatusCode.OK, (await Send(c, HttpMethod.Put, $"/api/admin/users/{lawyerId}/status", admin, new { status = "Disabled" })).StatusCode);
        var disabled = await Send(c, HttpMethod.Get, "/api/cases", lawyer);
        Assert.Equal(HttpStatusCode.Forbidden, disabled.StatusCode);
        Assert.Contains("موقوف", (await disabled.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("error").GetString());

        // نرجّع التسجيل مفتوح عشان باقي الـ tests في نفس الـ database.
        await Send(c, HttpMethod.Put, "/api/admin/settings", admin, new { signupsOpen = true });
    }

    [Fact]
    public async Task NonAdmin_CannotUseAdminEndpoints()
    {
        var c = Client();
        var user = Token(Guid.NewGuid(), "someone@t.local");

        Assert.Equal(HttpStatusCode.Forbidden, (await Send(c, HttpMethod.Get, "/api/admin/users", user)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Send(c, HttpMethod.Put, "/api/admin/settings", user, new { signupsOpen = true })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await c.GetAsync("/api/admin/users")).StatusCode);
    }

    [Fact]
    public async Task Admin_CannotBeDisabled_AndIsAlwaysActive()
    {
        var c = Client();
        var admin = Token(AdminId, "admin@t.local");
        var me = await (await Send(c, HttpMethod.Get, "/api/me", admin)).Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(me.GetProperty("isAdmin").GetBoolean());
        Assert.Equal("Active", me.GetProperty("status").GetString());

        Assert.Equal(HttpStatusCode.BadRequest, (await Send(c, HttpMethod.Put, $"/api/admin/users/{AdminId}/status", admin, new { status = "Disabled" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Send(c, HttpMethod.Put, $"/api/admin/users/{AdminId}/status", admin, new { status = "Banana" })).StatusCode);
    }
}

public class FeatureVisibilityTests(DatabaseFixture fx) : IClassFixture<DatabaseFixture>
{
    private const string Secret = "test-secret-that-is-at-least-32-bytes-long!!";
    private static readonly Guid AdminId = Guid.NewGuid();

    private HttpClient Client() => new WebApplicationFactory<Program>().WithWebHostBuilder(b =>
    {
        b.UseSetting("ConnectionStrings:Default", fx.AppConnectionString);
        b.UseSetting("Supabase:Url", "https://test-project.supabase.co");
        b.UseSetting("Supabase:JwtSecret", Secret);
        b.UseSetting("Admin:UserIds:0", AdminId.ToString());
        b.ConfigureTestServices(s => s.AddSingleton<ILlmClient>(new FakeLlm()));
    }).CreateClient();

    private static string Token(Guid user) => new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
    {
        Subject = new ClaimsIdentity([new Claim("sub", user.ToString()), new Claim("email", $"{user:N}@t.local")]),
        Issuer = "https://test-project.supabase.co/auth/v1",
        Audience = "authenticated",
        Expires = DateTime.UtcNow.AddMinutes(10),
        SigningCredentials = new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(Secret)), SecurityAlgorithms.HmacSha256),
    });

    private static Task<HttpResponseMessage> Send(HttpClient c, HttpMethod m, string url, string token, object? body = null)
    {
        var r = new HttpRequestMessage(m, url) { Content = body is null ? null : JsonContent.Create(body) };
        r.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return c.SendAsync(r);
    }

    [Fact]
    public async Task Defaults_ShowOnlyReadyFeatures()
    {
        var c = Client();
        var features = await (await Send(c, HttpMethod.Get, "/api/features", Token(Guid.NewGuid()))).Content.ReadFromJsonAsync<JsonElement>();
        var visible = features.EnumerateArray().Where(f => f.GetProperty("visible").GetBoolean()).Select(f => f.GetProperty("key").GetString()).ToHashSet();

        Assert.Equal(new HashSet<string?> { "dashboard", "case-analysis", "research", "timeline", "contradictions" }, visible);
        Assert.All(features.EnumerateArray().Where(f => !f.GetProperty("ready").GetBoolean()),
            f => Assert.False(f.GetProperty("visible").GetBoolean()));
    }

    [Fact]
    public async Task HidingRealFeature_BlocksItOnServer_ForUsersButNotAdmin()
    {
        var c = Client();
        var admin = Token(AdminId);
        var user = Token(Guid.NewGuid());

        Assert.Equal(HttpStatusCode.OK, (await Send(c, HttpMethod.Put, "/api/admin/features/case-analysis", admin, new { visible = false })).StatusCode);

        var blocked = await Send(c, HttpMethod.Get, "/api/cases", user);
        Assert.Equal(HttpStatusCode.Forbidden, blocked.StatusCode);
        Assert.Contains("مش متاحة", (await blocked.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("error").GetString());
        Assert.Equal(HttpStatusCode.OK, (await Send(c, HttpMethod.Get, "/api/cases", admin)).StatusCode);

        await Send(c, HttpMethod.Put, "/api/admin/features/case-analysis", admin, new { visible = true });
        Assert.Equal(HttpStatusCode.OK, (await Send(c, HttpMethod.Get, "/api/cases", user)).StatusCode);
    }

    [Fact]
    public async Task OnlyAdmin_CanChangeFeatures_AndUnknownKeysAreRejected()
    {
        var c = Client();
        Assert.Equal(HttpStatusCode.Forbidden, (await Send(c, HttpMethod.Put, "/api/admin/features/simulator", Token(Guid.NewGuid()), new { visible = true })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Send(c, HttpMethod.Put, "/api/admin/features/banana", Token(AdminId), new { visible = true })).StatusCode);
    }
}
