using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Hourmark.Api.Tests;

public class ProductionTests
{
    // No database is given, so this also proves that the health check does not need one.
    private readonly WebApplicationFactory<Program> _app = new WebApplicationFactory<Program>()
        .WithWebHostBuilder(builder => builder.UseEnvironment("Production"));

    [Fact]
    public async Task Health_check_answers() =>
        Assert.Equal(HttpStatusCode.OK, (await _app.CreateClient().GetAsync("/health")).StatusCode);

    [Fact]
    public async Task Api_description_is_closed() =>
        Assert.Equal(HttpStatusCode.NotFound, (await _app.CreateClient().GetAsync("/openapi/v1.json")).StatusCode);

    [Fact]
    public void Cookie_is_hidden_from_scripts_other_sites_and_unencrypted_traffic()
    {
        CookieBuilder cookie = _app.Services.GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>()
            .Get(IdentityConstants.ApplicationScheme).Cookie;

        Assert.True(cookie.HttpOnly);
        Assert.Equal(SameSiteMode.Strict, cookie.SameSite);
        Assert.Equal(CookieSecurePolicy.Always, cookie.SecurePolicy);
    }

    [Fact]
    public async Task Eleventh_account_request_in_a_minute_is_stopped()
    {
        HttpClient client = _app.CreateClient();
        List<HttpStatusCode> answers = [];

        // An empty body is refused before the database is asked, but still counts.
        for (int i = 0; i < 11; i++)
        {
            answers.Add((await client.PostAsJsonAsync("/api/account/login", new { })).StatusCode);
        }

        Assert.All(answers.Take(10), answer => Assert.Equal(HttpStatusCode.BadRequest, answer));
        Assert.Equal(HttpStatusCode.TooManyRequests, answers[10]);
    }
}
