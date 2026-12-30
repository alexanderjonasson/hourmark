# 3. One app serves the page and the API

Decided 2026-12-30

## Situation

The page is written in React and the API in .NET. They can be hosted separately or together. How the user stays signed in depends on that choice.

## Decision

The React app is built into the API project and served from the same address. Sign-in is a cookie that scripts cannot read and that the browser never sends with a request started by another site (`HttpOnly`, `SameSite=Strict`).

## Why

- With one address the cookie simply works, and no CORS rules are needed
- No sign-in token lies in the browser's storage, where a script that got into the page could take it
- There is one thing to deploy, so the page and the API are always the same version

## Also considered

- **Page on a separate static host**: it would show at once while the API wakes up, but needs CORS and a cookie that works between sites
- **Token (JWT) in the browser's storage**: common in examples, but easier to steal and hard to withdraw

## Consequences

- When the free server sleeps, the page is blank until it has started
- During development two servers run, and Vite passes API calls on to the .NET one
