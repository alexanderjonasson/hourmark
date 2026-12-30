# 2. Forecasts are calculated, never stored

Decided 2026-12-30

## Situation

The due date depends on the readings, the plan, when the service was last done, and today's date. All of them change, the last one by itself.

## Decision

Only what the user entered is stored. The forecast is calculated in C# each time the list is fetched, by one class that knows nothing about the database or the web. The page shows the answer and never calculates a date of its own.

## Why

- A stored date would be wrong as soon as something changed and one place forgot to update it. "Overdue" would also need a job that runs every night
- A class that only takes values and returns values is easy to test. Today's date is sent in, so a test gives the same answer every day
- The rules exist in one place and one language

## Also considered

- **Store the date and update it at every change**: a faster list, but more places that can go wrong
- **Calculate in SQL**: less data to fetch, but the rules would be harder to read and to test

## Consequences

- The list reads every reading of the user's machines. That is fine for some machines with a reading a week. With years of daily readings it should only fetch the ones the calculation uses. The place is marked in the code
- While you type new hours the tape moves at once, but the date changes only after saving
