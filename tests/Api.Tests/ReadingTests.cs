using System.Net;
using System.Net.Http.Json;
using Hourmark.Api.Data;
using Microsoft.AspNetCore.Mvc;

namespace Hourmark.Api.Tests;

[Collection("Api")]
public class ReadingTests(ApiFixture api) : IAsyncLifetime
{
    private HttpClient _client = null!;

    public async Task InitializeAsync() => _client = await api.CreateSignedInClientAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task Readings_are_listed_newest_first()
    {
        string readings = await CreateMachineAsync();
        await AddAsync(readings, "2026-12-29", 1200.5m);

        HttpResponseMessage response = await AddAsync(readings, "2026-12-01", 1060);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal(
            [new(new DateOnly(2026, 12, 29), 1200.5m), new(new DateOnly(2026, 12, 1), 1060)],
            await ListAsync(readings));
    }

    [Fact]
    public async Task Today_is_the_Swedish_date()
    {
        string readings = await CreateMachineAsync();

        Assert.Equal(HttpStatusCode.Created, (await AddAsync(readings, "2026-12-30", 1200)).StatusCode);
        await AssertRefusedAsync(await AddAsync(readings, "2026-12-31", 1210), "The date cannot be in the future.");
    }

    [Fact]
    public async Task Refused_reading_is_explained_and_not_saved()
    {
        string readings = await CreateMachineAsync();
        await AddAsync(readings, "2026-12-01", 1060);

        HttpResponseMessage response = await AddAsync(readings, "2026-12-29", 1059);

        await AssertRefusedAsync(response, "The reading cannot be lower than 1060 h from 2026-12-01.");
        Assert.Single(await ListAsync(readings));
    }

    [Fact]
    public async Task Readings_of_other_machines_do_not_matter()
    {
        await AddAsync(await CreateMachineAsync(), "2026-12-01", 5000);

        HttpResponseMessage response = await AddAsync(await CreateMachineAsync(), "2026-12-29", 100);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    public async Task Double_click_saves_the_reading_once()
    {
        using HttpClient slower = await ApiFixture.SignInNewUserAsync(FirstClick.CreateClient<MachineReading>(api));
        string readings = await CreateMachineAsync(slower);

        HttpResponseMessage response = await slower.PostAsJsonAsync(readings, new { date = "2026-12-29", hours = 1200 });

        await AssertRefusedAsync(response, "There is already a reading from 2026-12-29.");
        Assert.Single(await slower.GetFromJsonAsync<List<ReadingResponse>>(readings) ?? []);
    }

    [Theory]
    [InlineData("""{"hours":1200}""")]
    [InlineData("""{"date":"2026-12-29"}""")]
    [InlineData("""{"date":"2026-02-30","hours":1200}""")]
    [InlineData("""{"date":"2026-12-29","hours":-1}""")]
    [InlineData("""{"date":"2026-12-29","hours":1000001}""")]
    [InlineData("""{"date":"2026-12-29","hours":1200.555}""")]
    public async Task Incomplete_or_unreasonable_reading_is_refused(string body)
    {
        string readings = await CreateMachineAsync();

        HttpResponseMessage response = await _client.PostAsync(
            readings, new StringContent(body, null, "application/json"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Empty(await ListAsync(readings));
    }

    [Fact]
    public async Task Only_the_latest_reading_is_deleted()
    {
        string readings = await CreateMachineAsync();
        await AddAsync(readings, "2026-12-01", 1060);
        await AddAsync(readings, "2026-12-29", 12000);

        HttpResponseMessage response = await _client.DeleteAsync($"{readings}/latest");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal([new(new DateOnly(2026, 12, 1), 1060)], await ListAsync(readings));
    }

    [Fact]
    public async Task Deleting_without_readings_is_not_found()
    {
        string readings = await CreateMachineAsync();

        Assert.Equal(HttpStatusCode.NotFound, (await _client.DeleteAsync($"{readings}/latest")).StatusCode);
    }

    [Fact]
    public async Task Readings_of_an_unknown_machine_are_not_found()
    {
        const string readings = "/api/machines/999999/readings";

        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync(readings)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await AddAsync(readings, "2026-12-29", 1200)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.DeleteAsync($"{readings}/latest")).StatusCode);
    }

    private Task<string> CreateMachineAsync() => CreateMachineAsync(_client);

    private static async Task<string> CreateMachineAsync(HttpClient client)
    {
        HttpResponseMessage response = await client.PostAsJsonAsync("/api/machines", new { name = "Test machine" });
        response.EnsureSuccessStatusCode();
        return $"{response.Headers.Location}/readings";
    }

    private Task<HttpResponseMessage> AddAsync(string readings, string date, decimal hours) =>
        _client.PostAsJsonAsync(readings, new { date, hours });

    private async Task<List<ReadingResponse>> ListAsync(string readings) =>
        await _client.GetFromJsonAsync<List<ReadingResponse>>(readings) ?? [];

    private static async Task AssertRefusedAsync(HttpResponseMessage response, string error)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(error, (await response.Content.ReadFromJsonAsync<ProblemDetails>())?.Detail);
    }
}
