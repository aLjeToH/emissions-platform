using System.Net;
using System.Net.Http.Json;
using Emissions.Application.Analysis;
using Emissions.Application.Auth;
using Emissions.Application.Common;
using Emissions.Application.Facilities;
using Emissions.Application.Rules;
using Emissions.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;

namespace Emissions.IntegrationTests;

[Collection(ApiTestGroup.Name)]
public class AuthAndRolesTests(ApiFixture api)
{
    [Fact]
    public async Task Register_gives_the_Analyst_role_and_login_works()
    {
        var email = $"it-{Guid.NewGuid():N}@example.test";
        const string password = "Integration-Test-1!";

        var register = await api.Client.PostAsJsonAsync("/api/v1/auth/register", new { email, password });
        Assert.Equal(HttpStatusCode.Created, register.StatusCode);

        var client = await api.ClientForAsync(email, password);
        var me = await client.GetFromJsonAsync<CurrentUserDto>("/api/v1/auth/me");
        Assert.Equal([Roles.Analyst], me!.Roles);
    }

    [Fact]
    public async Task Browser_flow_keeps_the_refresh_token_in_an_HttpOnly_cookie()
    {
        // A fresh client per test: the cookie container must start empty.
        using var browser = api.CreateClient();

        var login = await browser.PostAsJsonAsync("/api/v1/auth/login",
            new { email = "analyst@demo.local", password = ApiFixture.DemoPassword, useRefreshCookie = true });
        var setCookie = Assert.Single(login.Headers.GetValues("Set-Cookie"));
        Assert.Contains("emissions_refresh=", setCookie, StringComparison.Ordinal);
        Assert.Contains("httponly", setCookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=strict", setCookie, StringComparison.OrdinalIgnoreCase);
        Assert.Null((await login.Content.ReadFromJsonAsync<TokenResponse>())!.RefreshToken);

        // Refresh with an empty body: the token comes from the cookie, the new one goes back into it.
        var refresh = await browser.PostAsync("/api/v1/auth/refresh", null);
        Assert.Equal(HttpStatusCode.OK, refresh.StatusCode);
        var tokens = await refresh.Content.ReadFromJsonAsync<TokenResponse>();
        Assert.Null(tokens!.RefreshToken);
        Assert.False(string.IsNullOrEmpty(tokens.AccessToken));

        // Without the cookie (another client) refresh is impossible.
        using var other = api.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await other.PostAsync("/api/v1/auth/refresh", null)).StatusCode);
    }

    [Fact]
    public async Task Parallel_refreshes_with_the_same_token_both_get_a_working_pair()
    {
        // Two tabs (or a reload) refresh at the same moment with the same token: nobody is logged out.
        var first = await NewUserTokensAsync();

        var responses = await Task.WhenAll(Enumerable.Range(0, 2)
            .Select(_ => api.Client.PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken = first.RefreshToken })));

        foreach (var response in responses)
        {
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var pair = await response.Content.ReadFromJsonAsync<TokenResponse>();
            var next = await api.Client.PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken = pair!.RefreshToken });
            Assert.Equal(HttpStatusCode.OK, next.StatusCode);
        }
    }

    [Fact]
    public async Task Reusing_a_replaced_token_after_the_leeway_revokes_every_session()
    {
        var (email, first) = await NewUserAsync();
        var refresh = await api.Client.PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken = first.RefreshToken });
        var second = await refresh.Content.ReadFromJsonAsync<TokenResponse>();

        // Pretend the rotation happened a minute ago (the leeway is 10 seconds).
        await api.ExecuteSqlAsync(
            """
            UPDATE t SET RevokedAt = DATEADD(MINUTE, -1, t.RevokedAt)
            FROM app.RefreshTokens t JOIN app.AspNetUsers u ON u.Id = t.UserId
            WHERE u.Email = @email AND t.RevokedReason = 'Rotated'
            """,
            new SqlParameter("@email", email));

        var reuse = await api.Client.PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken = first.RefreshToken });
        Assert.Equal(HttpStatusCode.Unauthorized, reuse.StatusCode);

        // Treated as theft: the valid token of the same user is revoked too.
        var afterReuse = await api.Client.PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken = second!.RefreshToken });
        Assert.Equal(HttpStatusCode.Unauthorized, afterReuse.StatusCode);
    }

    private async Task<TokenResponse> NewUserTokensAsync() => (await NewUserAsync()).Tokens;

    /// <summary>A new user per test, so revoking tokens does not touch the demo users of other tests.</summary>
    private async Task<(string Email, TokenResponse Tokens)> NewUserAsync()
    {
        var email = $"it-{Guid.NewGuid():N}@example.test";
        const string password = "Integration-Test-1!";
        (await api.Client.PostAsJsonAsync("/api/v1/auth/register", new { email, password })).EnsureSuccessStatusCode();
        var login = await api.Client.PostAsJsonAsync("/api/v1/auth/login", new { email, password });
        return (email, (await login.Content.ReadFromJsonAsync<TokenResponse>())!);
    }

    [Fact]
    public async Task Me_without_token_is_401_problem_details()
    {
        var response = await api.Client.GetAsync("/api/v1/auth/me");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Theory]
    [InlineData("analyst@demo.local", HttpStatusCode.Forbidden)]
    [InlineData("admin@demo.local", HttpStatusCode.OK)]
    public async Task Rules_are_for_admins_only(string user, HttpStatusCode expected)
    {
        var client = await api.ClientForAsync(user);
        Assert.Equal(expected, (await client.GetAsync("/api/v1/rules")).StatusCode);
    }

    [Fact]
    public async Task Assessments_need_a_token()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.Client.GetAsync("/api/v1/assessments/summary?year=2022")).StatusCode);
    }
}

[Collection(ApiTestGroup.Name)]
public class FacilityTests(ApiFixture api)
{
    [Fact]
    public async Task Country_filter_and_paging()
    {
        var page1 = await api.Client.GetFromJsonAsync<PagedResult<FacilityListItemDto>>("/api/v1/facilities?country=AT&pageSize=5&sort=id");
        var page2 = await api.Client.GetFromJsonAsync<PagedResult<FacilityListItemDto>>("/api/v1/facilities?country=AT&pageSize=5&sort=id&page=2");

        Assert.Equal(5, page1!.Items.Count);
        Assert.All(page1.Items.Concat(page2!.Items), f => Assert.Equal("AT", f.CountryCode));
        Assert.Equal(197, page1.TotalCount); // Austrian facilities in the seed
        Assert.True(page2.Items[0].Id > page1.Items[^1].Id);
    }

    [Fact]
    public async Task Invalid_query_is_400_with_field_errors()
    {
        var response = await api.Client.GetAsync("/api/v1/facilities?sort=bad&pageSize=500");
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("Sort", problem!.Errors.Keys);
        Assert.Contains("PageSize", problem.Errors.Keys);
    }
}

[Collection(ApiTestGroup.Name)]
public class RuleEditingTests(ApiFixture api)
{
    private static UpdateRuleRequest ToUpdate(RuleDetailsDto rule, decimal confidence, string rowVersion) => new(
        rule.DescriptionUa, rule.PriorityRank, rule.PriorityShift, rule.RecommendationUa, rule.ExplanationUa, confidence,
        rule.Conditions.Select(c => new RuleConditionInput(c.FactCode, c.Operator, c.Value)).ToList(), rowVersion);

    private static async Task<RuleDetailsDto> GetByCodeAsync(HttpClient admin, string code)
    {
        var list = await admin.GetFromJsonAsync<PagedResult<RuleListItemDto>>("/api/v1/rules?pageSize=100");
        var id = list!.Items.Single(r => r.Code == code).Id;
        return (await admin.GetFromJsonAsync<RuleDetailsDto>($"/api/v1/rules/{id}"))!;
    }

    [Fact]
    public async Task Update_is_audited_and_a_stale_RowVersion_gives_409()
    {
        var admin = await api.ClientForAsync("admin@demo.local");
        var rule = await GetByCodeAsync(admin, "R12");

        var updated = await admin.PutAsJsonAsync($"/api/v1/rules/{rule.Id}", ToUpdate(rule, 0.9m, rule.RowVersion));
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);
        var after = await updated.Content.ReadFromJsonAsync<RuleDetailsDto>();
        Assert.Equal(0.9m, after!.Confidence);
        Assert.NotEqual(rule.RowVersion, after.RowVersion);

        var stale = await admin.PutAsJsonAsync($"/api/v1/rules/{rule.Id}", ToUpdate(rule, 0.8m, rule.RowVersion));
        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);

        var audit = await admin.GetFromJsonAsync<PagedResult<RuleAuditDto>>("/api/v1/rules/audit?ruleCode=R12");
        var entry = Assert.Single(audit!.Items);
        Assert.Equal("Updated", entry.Action);
        Assert.Equal("admin@demo.local", entry.ChangedByEmail);
        Assert.Contains("0.9", entry.NewValueJson, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Normative_rule_cannot_be_edited()
    {
        var admin = await api.ClientForAsync("admin@demo.local");
        var rule = await GetByCodeAsync(admin, "R01");

        var response = await admin.PutAsJsonAsync($"/api/v1/rules/{rule.Id}", ToUpdate(rule, 0.5m, rule.RowVersion));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
    }
}

[Collection(ApiTestGroup.Name)]
public class AnalysisRunTests(ApiFixture api)
{
    [Fact]
    public async Task Run_is_queued_duplicate_is_409_and_it_completes()
    {
        var analyst = await api.ClientForAsync("analyst@demo.local");

        var accepted = await analyst.PostAsJsonAsync("/api/v1/analysis-runs", new { year = 2022 });
        Assert.Equal(HttpStatusCode.Accepted, accepted.StatusCode);
        Assert.NotNull(accepted.Headers.Location);

        var duplicate = await analyst.PostAsJsonAsync("/api/v1/analysis-runs", new { year = 2022 });
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);

        AnalysisRunDto? run;
        var deadline = DateTime.UtcNow.AddMinutes(2);
        do
        {
            await Task.Delay(500);
            run = await analyst.GetFromJsonAsync<AnalysisRunDto>(accepted.Headers.Location);
        }
        while (run!.Status is "Queued" or "Running" && DateTime.UtcNow < deadline);

        Assert.Equal("Completed", run.Status);
        Assert.Equal(2831, run.ProcessedCount); // cases of 2022 in the seed (PL, AT, HU)
        Assert.Equal("analyst@demo.local", run.RequestedByEmail);

        var list = await analyst.GetFromJsonAsync<PagedResult<AnalysisRunDto>>("/api/v1/analysis-runs");
        Assert.Equal("analyst@demo.local", list!.Items.Single(r => r.Id == run.Id).RequestedByEmail);
    }
}

[Collection(ApiTestGroup.Name)]
public class HealthTests(ApiFixture api)
{
    [Fact]
    public async Task Health_is_healthy()
    {
        var response = await api.Client.GetAsync("/health");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Healthy", await response.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }
}
