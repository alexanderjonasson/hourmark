using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Hourmark.Domain;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Hourmark.Api.Tests;

/// <summary>The demo must work without an account and without a database, so these tests have neither.</summary>
public class DemoTests(DemoTests.NoDatabase api) : IClassFixture<DemoTests.NoDatabase>
{
    internal static readonly JsonSerializerOptions Json =
        new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    [Fact]
    public async Task Visitor_sees_machines_services_and_readings()
    {
        HttpClient visitor = api.CreateClient();

        var machines = await visitor.GetFromJsonAsync<List<MachineResponse>>("/api/demo/machines");
        var services = await visitor.GetFromJsonAsync<List<ServiceResponse>>("/api/demo/services", Json);

        Assert.NotNull(machines);
        Assert.NotNull(services);
        Assert.Equal(machines.Select(machine => machine.Id), services.Select(service => service.MachineId).Distinct().Order());
        foreach (MachineResponse machine in machines)
        {
            var readings = await visitor.GetFromJsonAsync<List<ReadingResponse>>($"/api/demo/machines/{machine.Id}/readings");
            Assert.NotNull(readings);
            Assert.Equal(readings.MaxBy(reading => reading.Date), machine.LatestReading);
            Assert.Equal(readings.OrderByDescending(reading => reading.Date), readings);
        }
    }

    [Theory]
    [InlineData("POST", "/api/demo/machines")]
    [InlineData("POST", "/api/demo/machines/1/readings")]
    [InlineData("DELETE", "/api/demo/machines/1/readings/latest")]
    [InlineData("GET", "/api/demo/machines/99/readings")]
    public async Task Nothing_else_is_open(string method, string path)
    {
        HttpResponseMessage response = await api.CreateClient().SendAsync(new HttpRequestMessage(new HttpMethod(method), path));

        Assert.Contains(response.StatusCode, new[] { HttpStatusCode.NotFound, HttpStatusCode.MethodNotAllowed });
    }

    [Fact]
    public void Demo_looks_the_same_whatever_day_it_is_opened()
    {
        for (DateOnly today = new(2027, 1, 1); today.Year < 2029; today = today.AddDays(1))
        {
            List<ServiceResponse> services = Demo.ListServices(today);

            Assert.Equal(("Dumper", "Brake inspection", ServiceStatus.Overdue),
                (services[0].MachineName, services[0].PlanName, services[0].Forecast.Status));
            Assert.Equal(("Excavator", "Engine oil", today.AddDays(9)),
                (services[1].MachineName, services[1].PlanName, services[1].Forecast.DueDate));
            Assert.All(services.Skip(1), service =>
                Assert.Contains(service.Forecast.Status, new[] { ServiceStatus.DueSoon, ServiceStatus.Later }));
            Assert.Equal(DueReason.Months, services.Single(service => service.MachineName == "Roller").Forecast.Reason);
        }
    }

    [Fact]
    public async Task Demo_follows_the_rules_for_readings_and_services()
    {
        HttpClient visitor = api.CreateClient();
        var services = await visitor.GetFromJsonAsync<List<ServiceResponse>>("/api/demo/services", Json) ?? [];

        foreach (var machine in services.GroupBy(service => service.MachineId))
        {
            var readings = await visitor.GetFromJsonAsync<List<ReadingResponse>>($"/api/demo/machines/{machine.Key}/readings") ?? [];
            decimal[] hours = readings.Select(reading => (reading.Date, reading.Hours))
                .Concat(machine.Select(service => (service.LastDone!.Date, service.LastDone.Hours)))
                .Order()
                .Select(entry => entry.Hours)
                .ToArray();
            Assert.Equal(hours.Order(), hours);
        }
    }

    public sealed class NoDatabase : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder) =>
            builder.UseSetting("ConnectionStrings:Hourmark", "Server=127.0.0.1,1;Database=None;Connect Timeout=1");
    }
}
