using System.Net;
using System.Net.Http.Json;
using Hourmark.Api.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Hourmark.Api.Tests;

[Collection("Api")]
public class DriverTests(ApiFixture api) : IAsyncLifetime
{
    private HttpClient _owner = null!;
    private HttpClient _driver = null!;
    private string _machine = null!;

    public async Task InitializeAsync()
    {
        _owner = await api.CreateSignedInClientAsync();
        _driver = await api.CreateSignedInClientAsync();
        _machine = (await _owner.PostAsJsonAsync("/api/machines", new { name = "Excavator" })).Headers.Location!.ToString();
        await AddReadingAsync(_owner, "2026-12-01", 1060);
        await _owner.PostAsJsonAsync($"{_machine}/plans", new { name = "Engine oil", intervalHours = 250 });
    }

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task Driver_sees_the_machines_and_enters_hours()
    {
        await JoinAsync();

        HttpResponseMessage added = await AddReadingAsync(_driver, "2026-12-29", 1200);

        Assert.Equal(HttpStatusCode.Created, added.StatusCode);
        MachineResponse seenByDriver = Assert.Single(await MachinesAsync(_driver));
        Assert.False(seenByDriver.IsOwner);
        Assert.Equal(1200, seenByDriver.LatestReading?.Hours);
        Assert.Contains("Engine oil", await _driver.GetStringAsync("/api/services"));
        Assert.Equal(seenByDriver with { IsOwner = true }, Assert.Single(await MachinesAsync(_owner)));
    }

    [Fact]
    public async Task Driver_cannot_change_plans_or_see_the_other_drivers()
    {
        await JoinAsync();
        string plan = $"{_machine}/plans/{await PlanIdAsync()}";
        await _owner.PostAsJsonAsync($"{plan}/done", new { date = "2026-12-01", hours = 1060 });

        HttpResponseMessage[] answers =
        [
            await _driver.PostAsJsonAsync($"{_machine}/plans", new { name = "Filter", intervalHours = 500 }),
            await _driver.PostAsJsonAsync($"{plan}/done", new { date = "2026-12-02", hours = 1070 }),
            await _driver.DeleteAsync($"{plan}/done/latest"),
            await _driver.DeleteAsync(plan),
        ];

        Assert.All(answers, answer => Assert.Equal(HttpStatusCode.NotFound, answer.StatusCode));
        Assert.Empty(await DriversAsync(_driver));
    }

    [Fact]
    public async Task Driver_removes_only_readings_entered_by_that_driver()
    {
        await JoinAsync();
        await AddReadingAsync(_driver, "2026-12-29", 1200);

        HttpResponseMessage own = await _driver.DeleteAsync($"{_machine}/readings/latest");
        HttpResponseMessage owners = await _driver.DeleteAsync($"{_machine}/readings/latest");

        Assert.Equal(HttpStatusCode.NoContent, own.StatusCode);
        await AssertRefusedAsync(owners, "Somebody else entered this reading. Ask the owner to remove it.");
        Assert.Equal(1060, Assert.Single(await MachinesAsync(_owner)).LatestReading?.Hours);
    }

    [Fact]
    public async Task Owner_removes_a_reading_entered_by_a_driver()
    {
        await JoinAsync();
        await AddReadingAsync(_driver, "2026-12-29", 1200);

        Assert.Equal(HttpStatusCode.NoContent, (await _owner.DeleteAsync($"{_machine}/readings/latest")).StatusCode);
    }

    [Fact]
    public async Task Removed_driver_sees_nothing_and_cannot_use_the_link_again()
    {
        string token = await InviteAsync();
        await JoinAsync(_driver, token);
        DriverResponse driver = Assert.Single(await DriversAsync(_owner));

        HttpResponseMessage removed = await _owner.DeleteAsync($"/api/drivers/{driver.Id}");

        Assert.Equal(HttpStatusCode.NoContent, removed.StatusCode);
        Assert.Empty(await MachinesAsync(_driver));
        Assert.Equal("[]", await _driver.GetStringAsync("/api/services"));
        Assert.Equal(HttpStatusCode.NotFound, (await _driver.GetAsync($"{_machine}/readings")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await AddReadingAsync(_driver, "2026-12-29", 1200)).StatusCode);
        await AssertLinkRefusedAsync(await JoinAsync(_driver, token));
    }

    [Fact]
    public async Task Link_works_for_one_person_only()
    {
        string token = await InviteAsync();
        HttpClient other = await api.CreateSignedInClientAsync();

        HttpResponseMessage[] answers = await Task.WhenAll(JoinAsync(_driver, token), JoinAsync(other, token));

        Assert.Single(answers, answer => answer.StatusCode == HttpStatusCode.NoContent);
        await AssertLinkRefusedAsync(Assert.Single(answers, answer => answer.StatusCode != HttpStatusCode.NoContent));
        Assert.Single(await DriversAsync(_owner));
    }

    [Fact]
    public async Task Old_and_made_up_links_are_refused()
    {
        string token = await InviteAsync();
        using (IServiceScope scope = api.Services.CreateScope())
        {
            HourmarkDbContext db = scope.ServiceProvider.GetRequiredService<HourmarkDbContext>();
            string ownerId = await db.Machines
                .Where(machine => _machine.EndsWith("/" + machine.Id))
                .Select(machine => machine.OwnerId)
                .SingleAsync();
            await db.DriverInvites
                .Where(invite => invite.OwnerId == ownerId)
                .ExecuteUpdateAsync(set => set.SetProperty(invite => invite.ExpiresAt, invite => invite.ExpiresAt.AddDays(-7)));
        }

        await AssertLinkRefusedAsync(await JoinAsync(_driver, token));
        await AssertLinkRefusedAsync(await JoinAsync(_driver, "made-up"));
        Assert.Empty(await MachinesAsync(_driver));
    }

    [Fact]
    public async Task Own_link_is_refused_but_still_works_for_the_driver()
    {
        string token = await InviteAsync();

        await AssertRefusedAsync(await JoinAsync(_owner, token), "This is your own link. Send it to the driver.");
        Assert.Equal(HttpStatusCode.NoContent, (await JoinAsync(_driver, token)).StatusCode);
    }

    [Fact]
    public async Task Second_link_for_the_same_driver_changes_nothing()
    {
        await JoinAsync();

        Assert.Equal(HttpStatusCode.NoContent, (await JoinAsync(_driver, await InviteAsync())).StatusCode);
        Assert.Single(await DriversAsync(_owner));
    }

    [Fact]
    public async Task Owner_cannot_remove_somebody_elses_driver()
    {
        await JoinAsync();
        DriverResponse driver = Assert.Single(await DriversAsync(_owner));
        HttpClient other = await api.CreateSignedInClientAsync();

        Assert.Equal(HttpStatusCode.NotFound, (await other.DeleteAsync($"/api/drivers/{driver.Id}")).StatusCode);
        Assert.Single(await DriversAsync(_owner));
    }

    private async Task JoinAsync() =>
        (await JoinAsync(_driver, await InviteAsync())).EnsureSuccessStatusCode();

    private async Task<string> InviteAsync() =>
        (await (await _owner.PostAsync("/api/drivers/invites", null)).Content.ReadFromJsonAsync<InviteResponse>())!.Token;

    private static Task<HttpResponseMessage> JoinAsync(HttpClient client, string token) =>
        client.PostAsJsonAsync("/api/drivers/join", new { token });

    private Task<HttpResponseMessage> AddReadingAsync(HttpClient client, string date, decimal hours) =>
        client.PostAsJsonAsync($"{_machine}/readings", new { date, hours });

    private static async Task<List<MachineResponse>> MachinesAsync(HttpClient client) =>
        await client.GetFromJsonAsync<List<MachineResponse>>("/api/machines") ?? [];

    private static async Task<List<DriverResponse>> DriversAsync(HttpClient client) =>
        await client.GetFromJsonAsync<List<DriverResponse>>("/api/drivers") ?? [];

    private async Task<int> PlanIdAsync()
    {
        using IServiceScope scope = api.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<HourmarkDbContext>().Plans
            .Where(plan => _machine.EndsWith("/" + plan.MachineId))
            .Select(plan => plan.Id)
            .SingleAsync();
    }

    private static Task AssertLinkRefusedAsync(HttpResponseMessage answer) =>
        AssertRefusedAsync(answer, "This link has been used or is too old. Ask for a new one.");

    private static async Task AssertRefusedAsync(HttpResponseMessage answer, string reason)
    {
        Assert.Equal(HttpStatusCode.BadRequest, answer.StatusCode);
        Assert.Equal(reason, (await answer.Content.ReadFromJsonAsync<ProblemDetails>())?.Detail);
    }
}
