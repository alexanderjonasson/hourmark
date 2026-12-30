# Hourmark

Machines are serviced by running hours, not only by date. Hourmark turns the hour readings you enter into a day: "Engine oil on Excavator, about 8 January".

**[Try it](https://hourmark.azurewebsites.net)** without an account: "Test as owner" and "Test as driver" each give you made-up machines of your own, deleted after a day. There is also a [demo to just look at](https://hourmark.azurewebsites.net/#/demo). The free server sleeps when nobody uses it, so the first visit can take a minute.

![The demo: one measuring tape in hours per machine, with its services hanging from the hour where they are due](docs/demo.png)

Every machine is a measuring tape in hours. The black line is now, services hang from the hour where they are due, and red is overdue.

## Why this project

I worked as a service technician on drilling rigs at Epiroc before I became a developer. Hourmark starts from a question that comes with that kind of machine: which service is next, and when? The rules follow how service works in practice, such as intervals of 250, 500 and 1,000 hours, and time limits for machines that mostly stand still.

## What it does

- Keeps every hour reading and refuses one that cannot be right, such as fewer hours than last time
- Has several service plans per machine: by hours, by months, or both, where the one that comes first counts
- Forecasts the day a service is due from how much the machine is used
- Shows all machines on one page, with the most urgent service in the heading
- Lets drivers in with a link. They see the owner's machines and enter hours, but only the owner changes plans and marks services as done
- Shows only machines you own or drive. Any other machine answers 404, as if it did not exist

## How the date is calculated

A service is due every 250 hours and was last done at 1,000 h, so the next one is at 1,250 h.
The meter showed 1,060 h on 1 December and 1,200 h on 29 December. That is 140 hours in 28 days, or 5 a day.
The 50 hours that are left last 10 days: **8 January**.

The calculation is one C# class without database or web, [`ServiceCalculator.cs`](src/Domain/ServiceCalculator.cs), and this example is one of [its tests](tests/Domain.Tests/ServiceCalculatorTests.cs).

## Built with

| Part | Choice |
|---|---|
| API | C#, .NET 10, ASP.NET Core minimal API |
| Database | SQL Server with EF Core. Azure SQL live, Docker locally |
| Sign-in | ASP.NET Core Identity with a cookie |
| Page | React, TypeScript, Vite. All motion is CSS |
| Live | Azure App Service, deployed by GitHub Actions without a stored password |

Why it is built this way:

1. [SQL Server, also in the tests](docs/decisions/1-sql-server-also-in-the-tests.md)
2. [Forecasts are calculated, never stored](docs/decisions/2-forecasts-are-calculated-never-stored.md)
3. [One app serves the page and the API](docs/decisions/3-one-app-serves-the-page-and-the-api.md)
4. [Drivers are let in with a link](docs/decisions/4-drivers-are-let-in-with-a-link.md)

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

Open http://localhost:5278. The API and the page share that address. [`Hourmark.Api.http`](src/Api/Hourmark.Api.http) has an example of every request.

To change the page, also run `npm run dev --prefix web` and open the address it prints. It updates as you save and sends API calls to port 5278.

## Tests

The database must be running.

| Command | What it tests |
|---|---|
| `dotnet test` | The calculation, and the whole API against a real SQL Server in a database of its own |
| `npm test --prefix web` | What the page says about a service |
| `npm run test:browser --prefix web` | Two visits in Chrome: from the demo to an own account that lets a driver in, and the two test buttons. Build the page first |

GitHub runs all of them on every pull request. A push to `main` that passes updates the database and then the app.

## Not in version 1

- A forgotten password cannot be reset, because that needs email
- A machine cannot be changed or deleted, and a plan is changed by deleting it and adding it again
- A replaced hour meter, which starts again from zero, is not handled
