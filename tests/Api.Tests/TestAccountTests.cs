using System.Net;
using System.Net.Http.Json;
using Hourmark.Api.Data;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Hourmark.Api.Tests;

[Collection("Api")]
public class TestAccountTests(ApiFixture api)
{
    [Fact]
    public async Task Owner_gets_the_demo_machines_and_can_change_them()
    {
        HttpClient owner = await StartAsync("Owner");

        List<MachineResponse> machines = await MachinesAsync(owner);
        HttpResponseMessage plan = await owner.PostAsJsonAsync(
            $"/api/machines/{machines[0].Id}/plans", new { name = "Tracks", intervalHours = 500 });

        Assert.Equal(["Dumper", "Excavator", "Roller", "Wheel loader"], machines.Select(machine => machine.Name));
        Assert.All(machines, machine => Assert.True(machine.IsOwner));
        Assert.Equal(HttpStatusCode.Created, plan.StatusCode);
        Assert.Single(await owner.GetFromJsonAsync<List<DriverResponse>>("/api/drivers") ?? []);
        Assert.True((await owner.GetFromJsonAsync<AccountResponse>("/api/account"))?.IsTest);
    }

    [Fact]
    public async Task Copy_shows_the_same_services_as_the_demo()
    {
        HttpClient owner = await StartAsync("Owner");

        Assert.Equal(await ServicesAsync(owner, "/api/demo/services"), await ServicesAsync(owner, "/api/services"));
    }

    [Fact]
    public async Task Driver_enters_hours_but_cannot_change_plans()
    {
        HttpClient driver = await StartAsync("Driver");
        MachineResponse machine = (await MachinesAsync(driver))[0];

        HttpResponseMessage reading = await driver.PostAsJsonAsync(
            $"/api/machines/{machine.Id}/readings", new { date = "2026-12-30", hours = machine.LatestReading!.Hours + 5 });
        HttpResponseMessage plan = await driver.PostAsJsonAsync(
            $"/api/machines/{machine.Id}/plans", new { name = "Tracks", intervalHours = 500 });

        Assert.False(machine.IsOwner);
        Assert.Equal(HttpStatusCode.Created, reading.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, plan.StatusCode);
    }

    [Fact]
    public async Task Every_visitor_gets_a_copy_of_their_own()
    {
        HttpClient first = await StartAsync("Owner");
        HttpClient second = await StartAsync("Owner");
        int machine = (await MachinesAsync(first))[0].Id;

        Assert.DoesNotContain(await MachinesAsync(second), seen => seen.Id == machine);
        Assert.Equal(HttpStatusCode.NotFound, (await second.GetAsync($"/api/machines/{machine}")).StatusCode);
    }

    [Fact]
    public async Task Old_copies_are_deleted_and_nothing_else()
    {
        HttpClient realOwner = await api.CreateSignedInClientAsync();
        string realMachine =
            (await realOwner.PostAsJsonAsync("/api/machines", new { name = "Crane" })).Headers.Location!.ToString();
        HttpClient kept = await StartAsync("Owner");
        HttpClient old = await StartAsync("Driver");
        int oldMachine = (await MachinesAsync(old))[0].Id;
        // The visitor also drives for a real owner.
        var invite = await (await realOwner.PostAsync("/api/drivers/invites", null)).Content.ReadFromJsonAsync<InviteResponse>();
        (await old.PostAsJsonAsync("/api/drivers/join", new { token = invite!.Token })).EnsureSuccessStatusCode();
        (await old.PostAsJsonAsync($"{realMachine}/readings", new { date = "2026-12-29", hours = 70 })).EnsureSuccessStatusCode();
        string[] oldUsers = await ExpireAsync(oldMachine);

        await StartAsync("Owner");

        using IServiceScope scope = api.Services.CreateScope();
        HourmarkDbContext db = scope.ServiceProvider.GetRequiredService<HourmarkDbContext>();
        Assert.Equal(2, oldUsers.Length);
        Assert.False(await db.Users.AnyAsync(user => oldUsers.Contains(user.Id)));
        Assert.False(await db.Machines.AnyAsync(machine => machine.Id == oldMachine));
        Assert.Equal(4, (await MachinesAsync(kept)).Count);
        Assert.Equal(70, Assert.Single(await MachinesAsync(realOwner)).LatestReading?.Hours);
        Assert.Empty(await realOwner.GetFromJsonAsync<List<DriverResponse>>("/api/drivers") ?? []);
    }

    [Fact]
    public async Task Refused_when_there_are_too_many()
    {
        HttpClient visitor = api
            .WithWebHostBuilder(builder => builder.UseSetting("MaxTestAccounts", "0"))
            .CreateClient();

        HttpResponseMessage answer = await visitor.PostAsJsonAsync("/api/account/test", new { role = "Owner" });

        Assert.Equal(HttpStatusCode.ServiceUnavailable, answer.StatusCode);
        Assert.Equal(
            "Too many people are testing right now. The demo still works.",
            (await answer.Content.ReadFromJsonAsync<ProblemDetails>())?.Detail);
    }

    [Fact]
    public async Task Form_sent_from_another_site_is_refused()
    {
        HttpResponseMessage answer = await api.CreateClient().PostAsync(
            "/api/account/test", new FormUrlEncodedContent([new("role", "Owner")]));

        Assert.Equal(HttpStatusCode.UnsupportedMediaType, answer.StatusCode);
    }

    [Fact]
    public async Task Ordinary_account_is_not_a_test()
    {
        HttpClient alice = await api.CreateSignedInClientAsync();

        Assert.False((await alice.GetFromJsonAsync<AccountResponse>("/api/account"))?.IsTest);
    }

    private async Task<HttpClient> StartAsync(string role)
    {
        HttpClient visitor = api.CreateClient();
        (await visitor.PostAsJsonAsync("/api/account/test", new { role })).EnsureSuccessStatusCode();
        return visitor;
    }

    private static async Task<List<MachineResponse>> MachinesAsync(HttpClient client) =>
        await client.GetFromJsonAsync<List<MachineResponse>>("/api/machines") ?? [];

    // The ids differ between the copy and the demo, everything the visitor reads is the same.
    private static async Task<List<ServiceResponse>> ServicesAsync(HttpClient client, string path) =>
        (await client.GetFromJsonAsync<List<ServiceResponse>>(path, DemoTests.Json) ?? [])
            .ConvertAll(service => service with { MachineId = 0, PlanId = 0 });

    /// <summary>Lets the owner and the driver of a copy run out, and returns their ids.</summary>
    private async Task<string[]> ExpireAsync(int machineId)
    {
        using IServiceScope scope = api.Services.CreateScope();
        HourmarkDbContext db = scope.ServiceProvider.GetRequiredService<HourmarkDbContext>();
        string ownerId = await db.Machines
            .Where(machine => machine.Id == machineId).Select(machine => machine.OwnerId).SingleAsync();
        string driverId = await db.Drivers
            .Where(driver => driver.OwnerId == ownerId).Select(driver => driver.DriverId).SingleAsync();
        await db.TestAccounts
            .Where(account => account.UserId == ownerId || account.UserId == driverId)
            .ExecuteUpdateAsync(set => set.SetProperty(
                account => account.ExpiresAt, account => account.ExpiresAt.AddDays(-1)));
        return [ownerId, driverId];
    }
}
