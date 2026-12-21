# C4 model

> **Written for commit `1daa6b2`, 22 December 2026.** Since then two things changed, and these pages still show them the old way:
> the database is **SQL Server 2025**, not PostgreSQL, and the staff pages are **Next.js in `web/`**, not the Blazor program
> `CertVerify.AdminPortal`, which is deleted. For today's state read [document 03](../03_System_Architecture.md) and the [code maps](../CODEMAPS/architecture.md).

The [C4 model](https://c4model.com) shows the architecture as maps at different zoom levels, from
the whole system down to the code. These diagrams are the single source: arc42 links here instead
of copying them. They show what exists in the code at commit `1daa6b2`, not what is planned.

| Level | Diagram | Shows |
|-------|---------|-------|
| 1 | [System Context](01-system-context.md) | The platform, its users and external systems |
| 2 | [Container](02-container.md) | The running parts and how they talk |
| 3 | [Component](03-component.md) | The main parts inside the Web API, Admin Portal, Public Site and Worker |
| 4 | [Code](04-code.md) | The domain model |
| + | [Deployment](05-deployment.md) | Where the parts run today |

## Legend

```mermaid
flowchart LR
    p(["<b>Person</b>"])
    s["<b>Software system</b><br/>this one"]
    c["<b>Container</b>"]
    k["<b>Component</b>"]
    x["<b>External system</b>"]
    d[("<b>Data store</b>")]
    classDef c4person fill:#08427b,stroke:#052e56,color:#ffffff
    classDef c4system fill:#1168bd,stroke:#0b4884,color:#ffffff
    classDef c4container fill:#438dd5,stroke:#2e6295,color:#ffffff
    classDef c4component fill:#85bbf0,stroke:#5d82a8,color:#000000
    classDef c4external fill:#999999,stroke:#6b6b6b,color:#ffffff
    class p c4person
    class s c4system
    class c,d c4container
    class k c4component
    class x c4external
```

## Notation rules

1. Every element shows its name, type, technology and one responsibility.
2. Every arrow points one way and says what it does and how.
3. Every page names its level and scope.
4. At most about 20 elements per diagram.
5. The same thing has the same name on every page.
6. Only what exists in code or configuration is drawn. Planned parts are in
   [the build plan](../../plan.md).
