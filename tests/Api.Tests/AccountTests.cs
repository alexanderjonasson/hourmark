using System.Net;
using System.Net.Http.Json;
using Hourmark.Api.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Hourmark.Api.Tests;

[Collection("Api")]
public class AccountTests(ApiFixture api)
{
    private readonly string _email = ApiFixture.NewEmail();

    [Fact]
    public async Task Machines_are_still_there_after_signing_out_and_in_again()
    {
        HttpClient client = api.CreateClient();
        Assert.Equal(HttpStatusCode.NoContent, (await RegisterAsync(client)).StatusCode);
        await client.PostAsJsonAsync("/api/machines", new { name = "Excavator" });

        Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsync("/api/account/logout", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/machines")).StatusCode);

        // Phones like to add a space and a capital letter.
        HttpResponseMessage login = await LoginAsync(client, $"{_email.ToUpperInvariant()} ", ApiFixture.Password);
        Assert.Equal(HttpStatusCode.NoContent, login.StatusCode);
        Assert.Single(await client.GetFromJsonAsync<List<MachineResponse>>("/api/machines") ?? []);
    }

    [Fact]
    public async Task Password_is_never_saved_as_text()
    {
        await RegisterAsync(api.CreateClient());

        using IServiceScope scope = api.Services.CreateScope();
        IdentityUser user = await scope.ServiceProvider.GetRequiredService<HourmarkDbContext>().Users
            .SingleAsync(user => user.Email == _email);

        Assert.NotNull(user.PasswordHash);
        Assert.DoesNotContain(ApiFixture.Password, user.PasswordHash);
    }

    [Fact]
    public async Task Wrong_password_and_unknown_email_get_the_same_answer()
    {
        await RegisterAsync(api.CreateClient());

        HttpResponseMessage wrongPassword = await LoginAsync(api.CreateClient(), _email, "wrong password");
        HttpResponseMessage unknownEmail = await LoginAsync(api.CreateClient(), ApiFixture.NewEmail(), "wrong password");

        Assert.Equal(HttpStatusCode.Unauthorized, wrongPassword.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, unknownEmail.StatusCode);
        Assert.Equal(await DetailAsync(wrongPassword), await DetailAsync(unknownEmail));
    }

    [Fact]
    public async Task Account_is_locked_after_five_wrong_passwords()
    {
        await RegisterAsync(api.CreateClient());
        HttpClient client = api.CreateClient();
        for (int i = 0; i < 5; i++)
        {
            await LoginAsync(client, _email, "wrong password");
        }

        HttpResponseMessage correct = await LoginAsync(client, _email, ApiFixture.Password);

        Assert.Equal(HttpStatusCode.Unauthorized, correct.StatusCode);
    }

    [Fact]
    public async Task Email_can_only_be_used_once()
    {
        await RegisterAsync(api.CreateClient());

        await AssertEmailTakenAsync(await RegisterAsync(api.CreateClient()));
    }

    [Fact]
    public async Task Double_click_makes_one_account() =>
        await AssertEmailTakenAsync(await RegisterAsync(FirstClick.CreateClient<IdentityUser>(api)));

    [Fact]
    public async Task Email_with_Swedish_letters_works()
    {
        HttpResponseMessage response = await api.CreateClient().PostAsJsonAsync(
            "/api/account/register", new { email = $"åsa-{_email}", password = ApiFixture.Password });

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    [Theory]
    [InlineData("not an email", ApiFixture.Password)]
    [InlineData("", ApiFixture.Password)]
    [InlineData("short@example.com", "ninechars")]
    [InlineData("missing@example.com", "")]
    public async Task Bad_email_or_password_is_refused(string email, string password)
    {
        HttpResponseMessage response = await api.CreateClient().PostAsJsonAsync(
            "/api/account/register", new { email, password });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.False(response.Headers.Contains("Set-Cookie"));
    }

    private Task<HttpResponseMessage> RegisterAsync(HttpClient client) =>
        client.PostAsJsonAsync("/api/account/register", new { email = _email, password = ApiFixture.Password });

    private static Task<HttpResponseMessage> LoginAsync(HttpClient client, string email, string password) =>
        client.PostAsJsonAsync("/api/account/login", new { email, password });

    private static async Task<string?> DetailAsync(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<ProblemDetails>())?.Detail;

    private static async Task AssertEmailTakenAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("There is already an account with this email.", await DetailAsync(response));
    }
}
