# ADR-0013: Short JWT, refresh tokens that work once, and 2FA for all staff

**Date:** 2026-12-17 (written down on 2026-12-21)
**Status:** accepted
**Deciders:** project team

## Context

Only Board staff may create, approve and download certificates. A stolen password must not be enough to enter, and a stolen session must stop working soon. More than one client uses the API: the websites, Postman and later a phone.

## Decision

Staff accounts use ASP.NET Core Identity. Everyone logs in with a password and a 6-digit code from an authenticator app. The API then gives an access token (JWT, 15 minutes) and a refresh token (7 days). A refresh token works once and is replaced at each use.

## Alternatives considered

The options that were not chosen were not written down at the time. They are listed here for completeness.

### Login with a cookie session only
- **Pros:** the server can end a session at once.
- **Cons:** harder to use from Postman or a phone app.
- **Why not:** the API should work the same way for every client.

### An outside login service
- **Pros:** specialists look after the login.
- **Cons:** one more service and account.
- **Why not:** too much for a small system.

## Consequences

**Easier**
- A stolen password alone opens nothing.
- When an old refresh token comes back, the API ends all sessions of that user. Only a hash of each token is stored.

**Harder**
- A client that renews twice at the same time looks like a thief and is signed out. Every client must renew only once at a time ([document 15](../15_Three_Tier_Architecture_Plan.md), section 3.4).

**Note, 22 December 2026:** a reload cannot keep that rule: the new page sends the old cookie while the first answer is still on its way, often while the free host wakes up. So a replaced token that comes back within 30 seconds of its own replacement gets the newest token of its session instead of ending every session; if that session was signed out, it gets nothing and the other sessions go on. A copy used later still ends every session. The 30 seconds count from the token itself, so renewing again does not make them longer. Identity providers call this a grace period (issue #66).

**Risks**
- A user who was switched off keeps access until the token ends, at most 15 minutes. Step 7 of the [plan](../../plan.md) closes this.
- Until an account has set up 2FA, the password alone is enough to do it. Log in to every new account soon.
