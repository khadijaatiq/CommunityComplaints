using System.Net;
using CommunityComplaints.IntegrationTests.Infrastructure;

namespace CommunityComplaints.IntegrationTests;

/// <summary>
/// GET /health is what the deploy smoke test and an uptime monitor call to ask "is the app up
/// and can it reach its database?". It must answer without a login.
/// </summary>
public sealed class HealthTests(CommunityComplaintsAppFactory factory) : IntegrationTestBase(factory)
{
    [Fact]
    public async Task Health_endpoint_reports_healthy_when_the_database_is_reachable()
    {
        var response = await Factory.CreateBrowser().GetAsync("/health", Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await response.Content.ReadAsStringAsync(Ct)).ShouldBe("Healthy");
    }
}
