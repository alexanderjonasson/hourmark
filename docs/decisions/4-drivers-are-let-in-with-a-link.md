# 4. Drivers are let in with a link

Decided 2026-12-30

## Situation

The one who drives a machine knows its hours, but the owner decides about service. A driver needs to enter hours on somebody else's machines without being able to change anything else. The app sends no email and does not check that an email address is real.

## Decision

The owner makes a link and sends it to the driver. Whoever opens it, signs in and accepts becomes a driver for all of that owner's machines. The link works once and for 7 days.

## Why

- Typing the driver's email would not be safe: anyone could have registered that address first and been let in
- The owner can send the link in the way they already talk to the driver
- Being a driver belongs to the pair of owner and driver, not to the account. The same person can drive for one owner and own machines too

## Also considered

- **A role on the account** (`owner` or `driver`): simpler to check, but says nothing about whose machines it is for
- **Drivers per machine**: more exact, but more to set up for an owner with a few machines

## Consequences

- A link that ends up with the wrong person lets that person in. The owner sees who came in and can remove them
- Only a hash of the link's code is saved, so a leaked database gives no working links. The owner cannot see the link again, only make a new one
- A driver can remove the latest reading only if that driver entered it
- A driver gets 404 when trying to change a plan, the same answer as a stranger
