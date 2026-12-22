# ADR-0007: Docker Compose for the whole platform

**Date:** 2026-12-17, built on 2026-12-21 (written down on 2026-12-21)
**Status:** accepted
**Deciders:** project team

## Context

The platform has several parts: a database, the API, two websites, a worker and a web server for HTTPS. Everybody in the team, and the teacher, must be able to start all of them the same way.

## Decision

Every part is a Docker image. One Compose file starts them all, and only Nginx can be reached from outside ([document 12](../12_Deployment.md)).

## Alternatives considered

### Install each part by hand
- **Pros:** no Docker needed.
- **Cons:** many steps, and every computer ends up a little different.
- **Why not:** this option was not written down at the time. It is listed here for completeness.

## Consequences

**Easier**
- Two commands start the whole platform on a laptop or a server.
- The database is not reachable from outside.

**Harder**
- It needs a machine where Docker can run. Simple shared hosting cannot run it.

**Risks**
- The free hosting first chosen in [ADR-0011](0011-host-demo-on-monsterasp.md) has no Docker. The API now runs on Render, which builds the same Dockerfile, but without Compose ([ADR-0020](0020-api-on-render.md)). Compose stays the way to run a real installation, and step 2 of the [plan](../../plan.md) changes its database container to SQL Server ([ADR-0009](0009-use-sql-server.md)).
