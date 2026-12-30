# Hourmark

Hourmark will tell machine owners which service comes next on each machine, and about which day, based on the hour readings they enter.
The project is in early development, and nothing is ready to use yet.

## Run it locally

You need the .NET 10 SDK and Docker. Starting the database accepts the [SQL Server license](https://go.microsoft.com/fwlink/?linkid=857698) (Developer edition).

```
docker compose up -d --wait
dotnet tool restore
dotnet ef database update --project src/Api
dotnet run --project src/Api
```

The API answers on http://localhost:5278. `src/Api/Hourmark.Api.http` has an example of every request.

Run the tests with `dotnet test` while the database is running. They use a database of their own.

## Accounts

Sign-in uses ASP.NET Core Identity with a cookie. You only see your own machines: someone else's machine answers 404, as if it did not exist.
A forgotten password cannot be reset, because that needs email, which is not part of version 1.

## Deployment

Every push to `main` that passes the tests is published to Azure App Service. The database is updated first. GitHub signs in with OpenID Connect and the app reaches the database with its own Azure identity, so no password is stored. Health check: https://hourmark.azurewebsites.net/health
