using System.Net;
using System.Net.Http.Json;

namespace Hourmark.Api.Tests;

[Collection("Api")]
public class MachineTests(ApiFixture api) : IAsyncLifetime
{
    private HttpClient _client = null!;

    public async Task InitializeAsync() => _client = await api.CreateSignedInClientAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task Added_machine_can_be_read_back()
    {
        HttpResponseMessage response = await _client.PostAsJsonAsync(
            "/api/machines", new { name = "  Excavator ", model = "Volvo EC220", serialNumber = "VCE-1" });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        MachineResponse? saved = await _client.GetFromJsonAsync<MachineResponse>(response.Headers.Location);
        Assert.NotNull(saved);
        Assert.Equal(new MachineResponse(saved.Id, "Excavator", "Volvo EC220", "VCE-1", null, IsOwner: true), saved);
    }

    [Fact]
    public async Task Machine_shows_its_latest_reading_by_date()
    {
        Uri machine = (await _client.PostAsJsonAsync("/api/machines", new { name = "Excavator" })).Headers.Location!;
        await _client.PostAsJsonAsync($"{machine}/readings", new { date = "2026-11-01", hours = 900 });
        await _client.PostAsJsonAsync($"{machine}/readings", new { date = "2026-12-01", hours = 1060 });
        await _client.PostAsJsonAsync($"{machine}/readings", new { date = "2026-11-15", hours = 1000 });

        ReadingResponse expected = new(new DateOnly(2026, 12, 1), 1060);
        Assert.Equal(expected, (await _client.GetFromJsonAsync<MachineResponse>(machine))?.LatestReading);
        Assert.Equal(
            [expected],
            (await _client.GetFromJsonAsync<List<MachineResponse>>("/api/machines") ?? []).Select(m => m.LatestReading));
    }

    [Fact]
    public async Task List_is_sorted_by_name()
    {
        await _client.PostAsJsonAsync("/api/machines", new { name = "Wheel loader" });
        await _client.PostAsJsonAsync("/api/machines", new { name = "Dumper" });

        List<MachineResponse>? machines = await _client.GetFromJsonAsync<List<MachineResponse>>("/api/machines");

        Assert.NotNull(machines);
        Assert.Equal(["Dumper", "Wheel loader"], machines.Select(machine => machine.Name));
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("""{"name":""}""")]
    [InlineData("""{"name":"   "}""")]
    [InlineData("not json")]
    public async Task Machine_without_a_name_is_refused(string body)
    {
        HttpResponseMessage response = await _client.PostAsync(
            "/api/machines", new StringContent(body, null, "application/json"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Too_long_name_is_refused()
    {
        HttpResponseMessage response = await _client.PostAsJsonAsync("/api/machines", new { name = new string('x', 101) });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Unknown_machine_is_not_found() =>
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync("/api/machines/999999")).StatusCode);
}
