# Hourmark

Hourmark tells machine owners which service comes next on each machine, and about which day, based on the hour readings they enter.
It runs on https://hourmark.azurewebsites.net. The free server sleeps when nobody uses it, so the first visit can take a minute.

## Run it locally

You need the .NET 10 SDK, Node 24 and Docker. Starting the database accepts the [SQL Server license](https://go.microsoft.com/fwlink/?linkid=857698) (Developer edition).

```
docker compose up -d --wait
dotnet tool restore
dotnet ef database update --project src/Api
npm ci --prefix web
npm run build --prefix web
dotnet run --project src/Api
```

Open http://localhost:5278. The API and the page share that address. `src/Api/Hourmark.Api.http` has an example of every request.

To change the page, also run `npm run dev --prefix web` and open the address it prints. It updates as you save and sends API calls to port 5278.

Run the tests with `dotnet test` while the database is running. They use a database of their own. `npm test --prefix web` tests what the page says about a service.

## Accounts

Sign-in uses ASP.NET Core Identity with a cookie. You only see your own machines: someone else's machine answers 404, as if it did not exist.
A forgotten password cannot be reset, because that needs email, which is not part of version 1.

## Deployment

Every push to `main` that passes the tests is published to Azure App Service. The database is updated first. GitHub signs in with OpenID Connect and the app reaches the database with its own Azure identity, so no password is stored. Health check: https://hourmark.azurewebsites.net/health
