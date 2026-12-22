# ADR-0011: MonsterASP.NET's free plan for the course demo

**Date:** 2026-12-21, accepted 2026-12-22, for the course demo. The team confirms it by merging the pull request
**Status:** accepted and online, with a change: the API runs on Render ([ADR-0020](0020-api-on-render.md)). The database stays on MonsterASP.NET, and the pages go to Vercel ([ADR-0014](0014-pages-on-vercel.md))
**Deciders:** project team

## Context

The teacher should be able to open the running project on the internet. It must cost nothing, and nobody in the team wants to look after a server.

## Decision

One website on [MonsterASP.NET's free plan](https://www.monsterasp.net/ASP.NET-Freehosting/) holds the API, the Next.js files and the nightly check, with one SQL Server 2025 database. It is a course demo with made-up students only.

## Alternatives considered

### Microsoft Azure, free services
- **Pros:** [App Service Free](https://learn.microsoft.com/en-us/azure/azure-resource-manager/management/azure-subscription-service-limits) has 1,024 MB of memory and a certificate for its own address. [Azure SQL's free tier](https://learn.microsoft.com/en-us/azure/azure-sql/database/free-offer) has 32 GB for data and 32 GB for backups. [Students](https://azure.microsoft.com/en-us/free/students) need no credit card.
- **Cons:** 60 minutes of processor time a day, and an Azure account.
- **Why not:** MonsterASP.NET is what the project wants. Azure is the first thing to try if its HTTPS or memory becomes a problem.

### An own server with Docker
- **Pros:** runs today's version without changes ([document 12](../12_Deployment.md)). Open pull request [#52](https://github.com/sumaiya-akter-roshni/certificate-verification-platform/pull/52) adds HTTPS certificates and an installation with one command.
- **Cons:** someone pays for it and keeps it updated.
- **Why not:** cost. It stays the way for a real installation.

## Consequences

**Easier**
- .NET and SQL Server are ready to use, and there is no server to look after.

**Harder**
- HTTPS comes only after a [support ticket](https://www.monsterasp.net/ASP.NET-Freehosting/). Nobody should log in before that: the password would travel unprotected, and the browser does not keep the login cookie.
- The site [sleeps after 3 hours](https://help.monsterasp.net/websites/configuration/always-running) without visitors, and the plan has [no scheduled tasks](https://help.monsterasp.net/websites/configuration/scheduled-tasks) and no backups.

**Risks**
- Other customers have addresses under the same domain, and a browser counts them as the same site. [Document 15](../15_Three_Tier_Architecture_Plan.md), section 7, has the answer.
- The [terms](https://www.monsterasp.net/Terms/) forbid production use and real personal data on the free plan, and let the company limit or stop it at any time without notice. Keep real students out, and keep an export of the database.
- The program is restarted above [256 MB of memory](https://help.monsterasp.net/websites/configuration/memory-limit). A trial used 95 to 123 MB after 400 checks and 9 PDF files. It was not tried on the host itself.
