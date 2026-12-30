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

The API answers on http://localhost:5278. `src/Api/Hourmark.Api.http` has an example of every request. There is no sign-in yet, so do not put it on the internet.

Run the tests with `dotnet test` while the database is running. They use a database of their own.

## Deployment

Every push to `main` that passes the tests is published to Azure App Service. GitHub signs in with OpenID Connect, so no Azure password is stored. Only the health check is open until sign-in exists: https://hourmark.azurewebsites.net/health
