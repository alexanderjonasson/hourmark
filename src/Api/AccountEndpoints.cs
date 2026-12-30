using Hourmark.Api.Data;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Hourmark.Api;

public static class AccountEndpoints
{
    public const string RateLimit = "account";

    public static void MapAccount(this RouteGroupBuilder api)
    {
        RouteGroupBuilder account = api.MapGroup("/account").WithTags("Account");
        account.MapPost("/register", Register).AllowAnonymous().RequireRateLimiting(RateLimit);
        account.MapPost("/login", Login).AllowAnonymous().RequireRateLimiting(RateLimit);
        account.MapPost("/logout", Logout);
    }

    private static async Task<Results<NoContent, ProblemHttpResult>> Register(
        RegisterRequest request, UserManager<IdentityUser> users, SignInManager<IdentityUser> signIn)
    {
        string email = request.Email.Trim();
        IdentityUser user = new() { UserName = email, Email = email };
        IdentityResult result;
        try
        {
            result = await users.CreateAsync(user, request.Password);
        }
        catch (DbUpdateException exception) when (exception.IsDuplicateKey())
        {
            result = IdentityResult.Failed(users.ErrorDescriber.DuplicateUserName(email));
        }

        if (!result.Succeeded)
        {
            bool taken = result.Errors.Any(error => error.Code == nameof(IdentityErrorDescriber.DuplicateUserName));
            return Refuse(taken
                ? "There is already an account with this email."
                : string.Join(" ", result.Errors.Select(error => error.Description)));
        }

        await signIn.SignInAsync(user, isPersistent: true);
        return TypedResults.NoContent();
    }

    private static async Task<Results<NoContent, ProblemHttpResult>> Login(
        LoginRequest request, SignInManager<IdentityUser> signIn)
    {
        SignInResult result = await signIn.PasswordSignInAsync(
            request.Email.Trim(), request.Password, isPersistent: true, lockoutOnFailure: true);

        // One answer for every reason, so it does not tell which emails have an account.
        return result.Succeeded
            ? TypedResults.NoContent()
            : TypedResults.Problem(
                "Wrong email or password. After five wrong tries the account is locked for five minutes.",
                statusCode: StatusCodes.Status401Unauthorized);
    }

    private static async Task<NoContent> Logout(SignInManager<IdentityUser> signIn)
    {
        await signIn.SignOutAsync();
        return TypedResults.NoContent();
    }

    private static ProblemHttpResult Refuse(string error) =>
        TypedResults.Problem(error, statusCode: StatusCodes.Status400BadRequest);
}
