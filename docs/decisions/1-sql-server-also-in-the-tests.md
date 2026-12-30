# 1. SQL Server, also in the tests

Decided 2026-12-30

## Situation

The app needs a relational database: users own machines, and machines have readings and plans. It must be free to run. The project is also meant to show work with the tools that .NET employers ask for.

## Decision

SQL Server everywhere: Azure SQL live, and a container on the developer's computer and in CI. The API tests run against that container, not against EF Core's in-memory database.

## Why

- Of the .NET job ads checked before the project, more named SQL Server than PostgreSQL
- The free Azure SQL offer is enough for this app
- The database is part of the protection. It refuses two readings on the same date, and a plan without an interval. The in-memory database does not check such rules, so tests against it could pass while the app is wrong

## Also considered

- **PostgreSQL**: would work just as well technically
- **SQLite in the tests**: quicker to start, but stores decimals and dates differently from SQL Server

## Consequences

- The tests need Docker
- The free database sleeps after an hour, and the first question then takes up to a minute. The app tries again and the page says that the server is starting. The demo and the health check do not use the database at all
