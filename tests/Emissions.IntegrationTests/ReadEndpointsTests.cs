using System.Net;
using System.Net.Http.Json;
using Emissions.Application.Assessments;
using Emissions.Application.Common;
using Emissions.Application.Facilities;
using Emissions.Application.Stats;
using Emissions.Application.Users;
using Emissions.IntegrationTests.Infrastructure;

namespace Emissions.IntegrationTests;

/// <summary>Read endpoints against the seed (PL, AT, HU; Bełchatów power plant = facility 88920).</summary>
[Collection(ApiTestGroup.Name)]
public class ReadEndpointsTests(ApiFixture api)
{
    private const int Belchatow = 88920;

    [Fact]
    public async Task Facility_card_and_emissions()
    {
        var card = await api.Client.GetFromJsonAsync<FacilityDetailsDto>($"/api/v1/facilities/{Belchatow}");
        Assert.Equal("PL", card!.CountryCode);
        Assert.Equal("Poland", card.CountryName);
        Assert.NotNull(card.Latitude);

        var nox = await api.Client.GetFromJsonAsync<List<EmissionPointDto>>($"/api/v1/facilities/{Belchatow}/emissions?pollutant=NOX&from=2020&to=2022");
        Assert.NotNull(nox);
        Assert.Equal([2020, 2021, 2022], nox.Select(p => p.Year));
        Assert.Equal(26_600_000, nox[^1].ReleaseKg);

        Assert.Equal(HttpStatusCode.NotFound, (await api.Client.GetAsync("/api/v1/facilities/999999")).StatusCode);
    }

    [Fact]
    public async Task Statistics_for_the_dashboard()
    {
        var top = await api.Client.GetFromJsonAsync<List<TopEmitterDto>>("/api/v1/stats/top-emitters?year=2022&pollutant=NOX&limit=3");
        Assert.Equal(Belchatow, top![0].FacilityId);
        Assert.Equal([1, 2, 3], top.Select(t => t.Rank));

        var sectors = await api.Client.GetFromJsonAsync<List<SectorShareDto>>("/api/v1/stats/sector-share?year=2022&pollutant=CO2");
        Assert.Equal(100, sectors!.Sum(s => s.SharePercent), precision: 6);

        var trend = await api.Client.GetFromJsonAsync<List<CountryTrendPointDto>>("/api/v1/stats/country-trend?country=HU&pollutant=CO2");
        Assert.Equal(Enumerable.Range(2017, 6), trend!.Select(p => p.Year));

        var map = await api.Client.GetFromJsonAsync<List<MapPointDto>>("/api/v1/stats/map?year=2022&pollutant=CO2&country=AT");
        Assert.All(map!, p => Assert.Equal("AT", p.CountryCode));
    }

    [Fact]
    public async Task Assessments_summary_list_and_details()
    {
        var analyst = await api.ClientForAsync("analyst@demo.local");

        var summary = await analyst.GetFromJsonAsync<AssessmentSummaryDto>("/api/v1/assessments/summary?year=2021");
        Assert.Equal(5, summary!.ByPriority.Count);
        Assert.Equal(3021, summary.TotalCount); // cases of 2021 in the seed

        var critical = await analyst.GetFromJsonAsync<PagedResult<AssessmentListItemDto>>("/api/v1/assessments?year=2021&priority=4&country=PL&pageSize=5");
        Assert.All(critical!.Items, a => Assert.Equal("CRITICAL", a.Priority.Code));

        var byFacility = await analyst.GetFromJsonAsync<PagedResult<AssessmentListItemDto>>($"/api/v1/assessments?facilityId={Belchatow}&pageSize=100");
        Assert.NotEmpty(byFacility!.Items);
        Assert.All(byFacility.Items, a => Assert.Equal(Belchatow, a.FacilityId));
        Assert.Equal(3, byFacility.Items.Select(a => a.Year).Distinct().Count()); // conclusions 2020-2022 in the seed

        var details = await analyst.GetFromJsonAsync<AssessmentDetailsDto>($"/api/v1/assessments/{Belchatow}/NOX/2021");
        Assert.Equal(2022, details!.ForecastYear);
        Assert.NotEmpty(details.Rules);
        Assert.Contains(details.Rules, r => r.IsSelected && r.RuleType == "BASE");
        Assert.False(string.IsNullOrWhiteSpace(details.ExplanationUa));
    }

    [Fact]
    public async Task Admin_sees_users_and_cannot_remove_own_admin_role()
    {
        var admin = await api.ClientForAsync("admin@demo.local");

        var users = await admin.GetFromJsonAsync<PagedResult<UserDto>>("/api/v1/users?search=demo.local");
        var self = users!.Items.Single(u => u.Email == "admin@demo.local");
        Assert.Contains("Admin", self.Roles);

        var demote = await admin.PutAsJsonAsync($"/api/v1/users/{self.Id}/roles", new SetUserRolesRequest(["Analyst"]));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, demote.StatusCode);
    }
}
