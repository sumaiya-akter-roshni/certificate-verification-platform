# ADR-0020: The API runs on Render, not on MonsterASP.NET

**Date:** 2026-12-22. The team confirms it by merging the pull request
**Status:** accepted and online. The database stays on MonsterASP.NET ([ADR-0011](0011-host-demo-on-monsterasp.md)), and the pages stay on Vercel ([ADR-0014](0014-pages-on-vercel.md))
**Changes:** [ADR-0011](0011-host-demo-on-monsterasp.md), for the API only
**Deciders:** project team

## Context

The API was planned on MonsterASP.NET's free plan. On that plan HTTPS has to be switched on by the host's support, and it was not on yet. Vercel calls the API over HTTPS, so every call failed with a 502 and nobody could sign in. The API needs HTTPS now, but the database can stay where it is.

## Decision

The API runs on Render's free plan, in the Frankfurt region, as the service `deb-certverify-api`. Render builds `deploy/Dockerfile` from the root of the repository and starts `dotnet CertVerify.Api.dll`. Its health check is `/health`. The API reaches the database on MonsterASP.NET over TLS. Automatic deploys are off: a new version is started by hand in Render.

## Alternatives considered

### Wait for HTTPS on MonsterASP.NET
- **Pros:** the API stays on the host that [ADR-0011](0011-host-demo-on-monsterasp.md) chose, next to the database.
- **Cons:** nobody can sign in until support has switched HTTPS on.
- **Why not:** HTTPS was not on yet, and the demo could not wait for it.

### Vercel calls MonsterASP.NET over plain HTTP
- **Pros:** works at once, with nothing new to set up.
- **Cons:** passwords, login tokens and the shared secret would cross the internet unprotected.
- **Why not:** a platform that proves certificates cannot send passwords in the open, not even in a demo.

## Consequences

**Easier**
- HTTPS at once, with no support ticket. Render builds the Dockerfile of the repository; only the start command is given there.
- 512 MB of memory, where MonsterASP.NET gave 256 MB.

**Harder**
- The service sleeps after 15 minutes without a request. Render says that the first answer then takes about a minute; measured on 22 December 2026, it was 29 seconds. The pages wait up to 100 seconds for it, less than the 120 seconds that [Vercel allows](https://vercel.com/docs/limits), and say that the server is waking up.
- The nightly check runs inside the API, so it runs only while the service is awake, or at the next start. The nightly GitHub Action of [ADR-0012](0012-publish-ledger-head.md) can wake it, once `API_URL` on GitHub holds the address on Render.
- Three hosts instead of two. The API and its database are no longer in one place, so the database must accept connections from outside. Every query crosses the internet.

**Risks**
- Render's free plan blocks outgoing mail ports, so the ledger alarm e-mail cannot be sent from Render. The dashboard and the log still show a broken ledger.
- The disk is temporary. This is fine, because the API keeps nothing on disk in production.
- If the Render service is deleted or gets a new address, `API_ORIGIN` on Vercel and `API_URL` on GitHub must change too. `ORIGIN_SECRET` on Vercel and `ReverseProxy__Secret` on Render must hold the same value.
- The image also holds the pages, so they can be opened at the API's own address. The setting `NEXT_PUBLIC_DEMO=1` puts the demo banner on them too.
- The way back is MonsterASP.NET, with the workflow [deploy-api.yml](../../.github/workflows/deploy-api.yml) and the steps in [document 15](../15_Three_Tier_Architecture_Plan.md), section 8.
