using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace Hourmark.Api.Tests;

[Collection("Api")]
public class OwnershipTests(ApiFixture api)
{
    [Fact]
    public async Task Bob_gets_404_for_everything_about_Alices_machine()
    {
        HttpClient alice = await api.CreateSignedInClientAsync();
        HttpClient bob = await api.CreateSignedInClientAsync();
        Uri machine = (await alice.PostAsJsonAsync("/api/machines", new { name = "Excavator" })).Headers.Location!;
        await alice.PostAsJsonAsync($"{machine}/readings", new { date = "2026-12-01", hours = 1060 });

        HttpResponseMessage[] answers =
        [
            await bob.GetAsync(machine),
            await bob.GetAsync($"{machine}/readings"),
            await bob.PostAsJsonAsync($"{machine}/readings", new { date = "2026-12-29", hours = 1200 }),
            await bob.DeleteAsync($"{machine}/readings/latest"),
        ];

        Assert.All(answers, answer => Assert.Equal(HttpStatusCode.NotFound, answer.StatusCode));
        Assert.Empty(await bob.GetFromJsonAsync<List<MachineResponse>>("/api/machines") ?? []);
        // Nothing was changed for Alice.
        Assert.Equal(
            [new(new DateOnly(2026, 12, 1), 1060)],
            await alice.GetFromJsonAsync<List<ReadingResponse>>($"{machine}/readings") ?? []);
    }

    [Fact]
    public async Task Owner_sent_by_the_browser_is_ignored()
    {
        HttpClient alice = await api.CreateSignedInClientAsync();
        HttpClient bob = await api.CreateSignedInClientAsync();

        await bob.PostAsJsonAsync("/api/machines", new { name = "Dumper", ownerId = "alice", id = 1 });

        Assert.Empty(await alice.GetFromJsonAsync<List<MachineResponse>>("/api/machines") ?? []);
        Assert.Single(await bob.GetFromJsonAsync<List<MachineResponse>>("/api/machines") ?? []);
    }

    [Theory]
    [InlineData("GET", "/api/machines")]
    [InlineData("POST", "/api/machines")]
    [InlineData("GET", "/api/machines/1")]
    [InlineData("GET", "/api/machines/1/readings")]
    [InlineData("POST", "/api/machines/1/readings")]
    [InlineData("DELETE", "/api/machines/1/readings/latest")]
    [InlineData("GET", "/api/services")]
    [InlineData("POST", "/api/machines/1/plans")]
    [InlineData("DELETE", "/api/machines/1/plans/1")]
    [InlineData("POST", "/api/machines/1/plans/1/done")]
    [InlineData("DELETE", "/api/machines/1/plans/1/done/latest")]
    [InlineData("GET", "/api/drivers")]
    [InlineData("DELETE", "/api/drivers/1")]
    [InlineData("POST", "/api/drivers/invites")]
    [InlineData("POST", "/api/drivers/join")]
    [InlineData("GET", "/api/account")]
    [InlineData("POST", "/api/account/logout")]
    public async Task Without_sign_in_the_answer_is_401(string method, string path)
    {
        HttpResponseMessage answer = await api.CreateClient().SendAsync(new HttpRequestMessage(new(method), path));

        Assert.Equal(HttpStatusCode.Unauthorized, answer.StatusCode);
    }

    // Fails when somebody adds an endpoint and forgets to protect it.
    [Fact]
    public void Only_these_endpoints_are_open()
    {
        IEnumerable<string?> open = api.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>()
            .Where(endpoint => endpoint.Metadata.GetMetadata<IAuthorizeData>() is null
                || endpoint.Metadata.GetMetadata<IAllowAnonymous>() is not null)
            .Select(endpoint => endpoint.RoutePattern.RawText)
            .Order();

        // The API description exists in Development only, see ProductionTests.
        Assert.Equal(
            [
                "/api/account/login",
                "/api/account/register",
                "/api/account/test",
                "/api/demo/machines",
                "/api/demo/machines/{machineId:int}/readings",
                "/api/demo/services",
                "/health",
                "/openapi/{documentName}.json",
            ],
            open);
    }
}
