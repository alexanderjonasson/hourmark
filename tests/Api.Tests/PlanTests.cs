using System.Data.Common;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Hourmark.Api.Data;
using Hourmark.Domain;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;

namespace Hourmark.Api.Tests;

[Collection("Api")]
public class PlanTests(ApiFixture api) : IAsyncLifetime
{
    private static readonly JsonSerializerOptions Json =
        new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    private HttpClient _client = null!;

    public async Task InitializeAsync() => _client = await api.CreateSignedInClientAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task Example_from_the_project_plan_is_due_on_8_January()
    {
        string machine = await CreateMachineAsync("Excavator");
        await AddReadingAsync(machine, "2026-12-01", 1060);
        await AddReadingAsync(machine, "2026-12-29", 1200);
        string plan = await CreatePlanAsync(machine, "Engine oil", 250, 12);

        HttpResponseMessage response = await MarkAsDoneAsync(plan, "2026-03-01", 1000);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        ServiceResponse service = Assert.Single(await ListAsync());
        Assert.Equal(("Excavator", "Engine oil", 250, 12),
            (service.MachineName, service.PlanName, service.IntervalHours, service.IntervalMonths));
        Assert.Equal(new ServiceDone(new DateOnly(2026, 3, 1), 1000), service.LastDone);
        Assert.Equal(
            new ServiceForecast(ServiceStatus.DueSoon, new DateOnly(2027, 1, 8), DueReason.Hours, 50, 5),
            service.Forecast);
    }

    [Fact]
    public async Task Status_and_reason_are_sent_as_words()
    {
        string machine = await CreateMachineAsync();
        await AddReadingAsync(machine, "2026-12-29", 1200);
        await CreatePlanAsync(machine, "Inspection", null, 12);

        string json = await _client.GetStringAsync("/api/services");

        Assert.Contains("\"status\":\"Later\"", json);
        Assert.Contains("\"reason\":\"Months\"", json);
    }

    [Fact]
    public async Task Most_urgent_service_comes_first()
    {
        string loader = await CreateMachineAsync("Wheel loader");
        await AddReadingAsync(loader, "2026-01-15", 500);
        await CreatePlanAsync(loader, "Later", null, 24);
        await CreatePlanAsync(loader, "Overdue", null, 1);
        await CreatePlanAsync(loader, "Unknown", 250, null);
        string dumper = await CreateMachineAsync("Dumper");
        await AddReadingAsync(dumper, "2026-01-20", 500);
        await CreatePlanAsync(dumper, "Due soon", null, 12);
        await CreatePlanAsync(dumper, "Overdue a little less", null, 1);

        List<ServiceResponse> services = await ListAsync();

        Assert.Equal(
            ["Overdue", "Overdue a little less", "Due soon", "Later", "Unknown"],
            services.Select(service => service.PlanName));
    }

    [Fact]
    public async Task List_asks_the_database_equally_often_with_many_machines()
    {
        QueryCounter counter = new();
        using HttpClient client = await ApiFixture.SignInNewUserAsync(api
            .WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
                services.ConfigureDbContext<HourmarkDbContext>(options => options.AddInterceptors(counter))))
            .CreateClient());
        await AddMachineWithTwoPlansAsync();
        int withOneMachine = await CountQueriesAsync(2);
        for (int i = 0; i < 5; i++)
        {
            await AddMachineWithTwoPlansAsync();
        }

        Assert.Equal(withOneMachine, await CountQueriesAsync(12));

        async Task AddMachineWithTwoPlansAsync()
        {
            string machine = await CreateMachineAsync(client: client);
            await AddReadingAsync(machine, "2026-12-29", 1200, client);
            await CreatePlanAsync(machine, "Engine oil", 250, null, client);
            await CreatePlanAsync(machine, "Inspection", null, 12, client);
        }

        async Task<int> CountQueriesAsync(int expectedServices)
        {
            counter.Count = 0;
            Assert.Equal(expectedServices, (await ListAsync(client)).Count);
            return counter.Count;
        }
    }

    [Theory]
    [InlineData("""{"name":"Engine oil"}""")]
    [InlineData("""{"name":"Engine oil","intervalHours":0}""")]
    [InlineData("""{"name":"Engine oil","intervalHours":-250}""")]
    [InlineData("""{"name":"Engine oil","intervalHours":20001}""")]
    [InlineData("""{"name":"Engine oil","intervalHours":250.5}""")]
    [InlineData("""{"name":"Engine oil","intervalMonths":0}""")]
    [InlineData("""{"name":"Engine oil","intervalMonths":121}""")]
    [InlineData("""{"name":"Engine oil","intervalHours":250,"intervalMonths":-1}""")]
    [InlineData("""{"name":" ","intervalHours":250}""")]
    [InlineData("""{"intervalHours":250}""")]
    public async Task Incomplete_or_unreasonable_plan_is_refused(string body)
    {
        string machine = await CreateMachineAsync();

        HttpResponseMessage response = await _client.PostAsync(
            $"{machine}/plans", new StringContent(body, null, "application/json"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Empty(await ListAsync());
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(20_000, 120)]
    public async Task Smallest_and_largest_interval_are_accepted(int hours, int months)
    {
        await CreatePlanAsync(await CreateMachineAsync(), "Engine oil", hours, months);

        Assert.Single(await ListAsync());
    }

    [Fact]
    public async Task Database_refuses_a_plan_without_interval()
    {
        int machineId = int.Parse((await CreateMachineAsync()).Split('/')[^1]);
        using IServiceScope scope = api.Services.CreateScope();
        HourmarkDbContext db = scope.ServiceProvider.GetRequiredService<HourmarkDbContext>();
        db.Plans.Add(new MachinePlan { MachineId = machineId, Name = "Engine oil" });

        DbUpdateException exception = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());

        Assert.Contains("CK_Plans_Interval", Assert.IsType<SqlException>(exception.InnerException).Message);
    }

    [Fact]
    public async Task Plan_name_is_used_once_per_machine()
    {
        string machine = await CreateMachineAsync();
        await CreatePlanAsync(machine, "Engine oil", 250, null);
        await CreatePlanAsync(await CreateMachineAsync(), "Engine oil", 250, null);

        HttpResponseMessage response = await _client.PostAsJsonAsync(
            $"{machine}/plans", new { name = " engine oil ", intervalHours = 500 });

        await AssertRefusedAsync(response, "The machine already has a plan with this name.");
        Assert.Equal(2, (await ListAsync()).Count);
    }

    [Theory]
    [InlineData("2026-12-31", 1200, "The date cannot be in the future.")]
    [InlineData("2026-12-30", 1199, "The reading cannot be lower than 1200 h from 2026-12-29.")]
    [InlineData("2026-12-10", 1201, "The reading cannot be higher than 1200 h from 2026-12-29.")]
    [InlineData("2026-12-30", 1200.555, "The reading can have at most two decimals.")]
    public async Task Service_that_does_not_fit_the_readings_is_refused(string date, decimal hours, string error)
    {
        string machine = await CreateMachineAsync();
        await AddReadingAsync(machine, "2026-12-29", 1200);
        string plan = await CreatePlanAsync(machine, "Engine oil", 250, null);

        await AssertRefusedAsync(await MarkAsDoneAsync(plan, date, hours), error);
        Assert.Null(Assert.Single(await ListAsync()).LastDone);
    }

    // Without this, a mistyped service would hide the next one for years.
    [Fact]
    public async Task Mistyped_service_is_noticed_at_the_next_reading_and_can_be_undone()
    {
        string machine = await CreateMachineAsync();
        await AddReadingAsync(machine, "2026-12-01", 1200);
        string plan = await CreatePlanAsync(machine, "Engine oil", 250, null);
        await MarkAsDoneAsync(plan, "2026-12-01", 1200);
        await MarkAsDoneAsync(plan, "2026-12-20", 12500);

        await AssertRefusedAsync(
            await AddReadingAsync(machine, "2026-12-29", 1300),
            "The reading cannot be lower than 12500 h from 2026-12-20.");

        Assert.Equal(HttpStatusCode.NoContent, (await _client.DeleteAsync($"{plan}/done/latest")).StatusCode);
        Assert.Equal(1200, Assert.Single(await ListAsync()).LastDone?.Hours);
        Assert.Equal(HttpStatusCode.Created, (await AddReadingAsync(machine, "2026-12-29", 1300)).StatusCode);
    }

    [Fact]
    public async Task Service_and_reading_on_the_same_day_may_differ()
    {
        string machine = await CreateMachineAsync();
        await AddReadingAsync(machine, "2026-12-29", 1200);
        string plan = await CreatePlanAsync(machine, "Engine oil", 250, null);

        Assert.Equal(HttpStatusCode.NoContent, (await MarkAsDoneAsync(plan, "2026-12-29", 1204)).StatusCode);
    }

    [Fact]
    public async Task Double_click_marks_as_done_once()
    {
        string plan = await CreatePlanAsync(await CreateMachineAsync(), "Engine oil", 250, null);

        Assert.Equal(HttpStatusCode.NoContent, (await MarkAsDoneAsync(plan, "2026-12-29", 1200)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await MarkAsDoneAsync(plan, "2026-12-29", 1200)).StatusCode);

        // One undo is enough.
        await _client.DeleteAsync($"{plan}/done/latest");
        Assert.Null(Assert.Single(await ListAsync()).LastDone);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.DeleteAsync($"{plan}/done/latest")).StatusCode);
    }

    [Fact]
    public async Task Two_services_on_the_same_day_are_both_kept()
    {
        string plan = await CreatePlanAsync(await CreateMachineAsync(), "Engine oil", 250, null);
        await MarkAsDoneAsync(plan, "2026-12-29", 1204);
        await MarkAsDoneAsync(plan, "2026-12-29", 1200);

        Assert.Equal(1204, Assert.Single(await ListAsync()).LastDone?.Hours);
        await _client.DeleteAsync($"{plan}/done/latest");
        Assert.Equal(1200, Assert.Single(await ListAsync()).LastDone?.Hours);
    }

    [Fact]
    public async Task Deleted_plan_is_gone_together_with_its_services()
    {
        string machine = await CreateMachineAsync();
        string plan = await CreatePlanAsync(machine, "Engine oil", 250, null);
        await CreatePlanAsync(machine, "Inspection", null, 12);
        await MarkAsDoneAsync(plan, "2026-12-29", 1200);

        Assert.Equal(HttpStatusCode.NoContent, (await _client.DeleteAsync(plan)).StatusCode);

        Assert.Equal("Inspection", Assert.Single(await ListAsync()).PlanName);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.DeleteAsync(plan)).StatusCode);
    }

    [Fact]
    public async Task Bob_gets_404_for_everything_about_Alices_plan()
    {
        string machine = await CreateMachineAsync();
        string plan = await CreatePlanAsync(machine, "Engine oil", 250, null);
        await MarkAsDoneAsync(plan, "2026-12-01", 1000);
        HttpClient bob = await api.CreateSignedInClientAsync();
        // Alice's plan through a machine that really is Bob's.
        string mixed = $"{await CreateMachineAsync(client: bob)}/plans/{plan.Split('/')[^1]}";
        var done = new { date = "2026-12-29", hours = 1200 };

        HttpResponseMessage[] answers =
        [
            await bob.PostAsJsonAsync($"{machine}/plans", new { name = "Inspection", intervalMonths = 12 }),
            await bob.PostAsJsonAsync($"{plan}/done", done),
            await bob.DeleteAsync($"{plan}/done/latest"),
            await bob.DeleteAsync(plan),
            await bob.PostAsJsonAsync($"{mixed}/done", done),
            await bob.DeleteAsync($"{mixed}/done/latest"),
            await bob.DeleteAsync(mixed),
        ];

        Assert.All(answers, answer => Assert.Equal(HttpStatusCode.NotFound, answer.StatusCode));
        Assert.Empty(await ListAsync(bob));
        // Nothing was changed for Alice.
        Assert.Equal(1000, Assert.Single(await ListAsync()).LastDone?.Hours);
    }

    // Otherwise the hours would be compared with the meter of another machine.
    [Fact]
    public async Task Plan_is_only_found_on_its_own_machine()
    {
        string plan = await CreatePlanAsync(await CreateMachineAsync(), "Engine oil", 250, null);
        string wrong = $"{await CreateMachineAsync()}/plans/{plan.Split('/')[^1]}";

        Assert.Equal(HttpStatusCode.NotFound, (await MarkAsDoneAsync(wrong, "2026-12-29", 1200)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.DeleteAsync(wrong)).StatusCode);
    }

    private async Task<string> CreateMachineAsync(string name = "Test machine", HttpClient? client = null)
    {
        HttpResponseMessage response = await (client ?? _client).PostAsJsonAsync("/api/machines", new { name });
        response.EnsureSuccessStatusCode();
        return response.Headers.Location!.ToString();
    }

    private Task<HttpResponseMessage> AddReadingAsync(
        string machine, string date, decimal hours, HttpClient? client = null) =>
        (client ?? _client).PostAsJsonAsync($"{machine}/readings", new { date, hours });

    private async Task<string> CreatePlanAsync(
        string machine, string name, int? intervalHours, int? intervalMonths, HttpClient? client = null)
    {
        HttpResponseMessage response = await (client ?? _client).PostAsJsonAsync(
            $"{machine}/plans", new { name, intervalHours, intervalMonths });
        response.EnsureSuccessStatusCode();
        return $"{machine}/plans/{(await response.Content.ReadFromJsonAsync<PlanResponse>())!.Id}";
    }

    private Task<HttpResponseMessage> MarkAsDoneAsync(string plan, string date, decimal hours) =>
        _client.PostAsJsonAsync($"{plan}/done", new { date, hours });

    private async Task<List<ServiceResponse>> ListAsync(HttpClient? client = null) =>
        await (client ?? _client).GetFromJsonAsync<List<ServiceResponse>>("/api/services", Json) ?? [];

    private static async Task AssertRefusedAsync(HttpResponseMessage response, string error)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(error, (await response.Content.ReadFromJsonAsync<ProblemDetails>())?.Detail);
    }

    private sealed class QueryCounter : DbCommandInterceptor
    {
        public int Count { get; set; }

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default)
        {
            Count++;
            return ValueTask.FromResult(result);
        }
    }
}
