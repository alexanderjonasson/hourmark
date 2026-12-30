using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Hourmark.Api.Tests;

public class ProductionTests
{
    // No database is given, so this also proves that the health check does not need one.
    private readonly HttpClient _client = new WebApplicationFactory<Program>()
        .WithWebHostBuilder(builder => builder.UseEnvironment("Production"))
        .CreateClient();

    [Fact]
    public async Task Health_check_answers() =>
        Assert.Equal(HttpStatusCode.OK, (await _client.GetAsync("/health")).StatusCode);

    [Theory]
    [InlineData("/api/machines")]
    [InlineData("/api/machines/1")]
    [InlineData("/api/machines/1/readings")]
    [InlineData("/openapi/v1.json")]
    public async Task Nothing_else_is_open_before_sign_in_exists(string path) =>
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync(path)).StatusCode);
}
