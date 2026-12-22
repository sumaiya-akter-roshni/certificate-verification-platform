# C4 Deployment

How the platform runs today. For developers and operators. There are two ways: everything in Docker,
or the parts directly on a developer machine. No production server is set up yet; it would use
the Docker setup (`docs/12_Deployment.md` section 5).

## Everything in Docker

```mermaid
flowchart TB
    browser(["<b>Browser</b><br/>Verifier or Board staff"])
    subgraph host ["One machine [Deployment node: Docker Compose]"]
        nginxC["<b>Nginx</b><br/>[Reverse proxy, HTTPS]<br/>ports 80 and 443"]
        apiC["<b>Web API</b><br/>[Container: ASP.NET Core 10]<br/>holds the page files and runs the nightly check<br/>in networks web and data"]
        subgraph datanet ["Network: data"]
            setupC["<b>database-setup</b><br/>[Runs once, then stops]"]
            userC["<b>database-user</b><br/>[Runs once, then stops]"]
            dbC[("<b>Database</b><br/>[Container: SQL Server 2025]")]
            backupC["<b>backup</b><br/>[Only on request]"]
        end
    end
    browser -->|"Opens the public or admin host<br/>[HTTPS]"| nginxC
    nginxC -->|"Both hosts, the public host gets the pages and /api/v1/public/<br/>[HTTP]"| apiC
    apiC -->|"Reads and writes as the application user<br/>[TCP]"| dbC
    setupC -->|"Updates tables as owner<br/>[TCP]"| dbC
    userC -->|"Makes the limited application login<br/>[TCP]"| dbC
    backupC -->|"Saves the database<br/>[TCP]"| dbC

    classDef c4person fill:#08427b,stroke:#052e56,color:#ffffff
    classDef c4container fill:#438dd5,stroke:#2e6295,color:#ffffff
    class browser c4person
    class nginxC,apiC,setupC,userC,dbC,backupC c4container
    style host fill:none,stroke:#444444
    style datanet fill:none,stroke:#444444,stroke-dasharray:5 5
```

## Developer machine

```mermaid
flowchart TB
    subgraph machine ["Developer machine [Deployment node: .NET 10 SDK, Node.js 24]"]
        publicI["<b>Staff and Public Site</b><br/>[Container: Next.js, npm run dev]<br/>localhost:7171"]
        apiI["<b>Web API</b><br/>[Container: ASP.NET Core 10]<br/>localhost:7071, or 5283 without HTTPS"]
        subgraph docker ["Docker [Deployment node: container runtime]"]
            dbI[("<b>Database</b><br/>[Container: SQL Server 2025]")]
        end
    end
    publicI -->|"Passes on /api<br/>[HTTP, port 5283]"| apiI
    apiI -->|"Connects with ConnectionStrings:CertVerify<br/>[TCP]"| dbI

    classDef c4container fill:#438dd5,stroke:#2e6295,color:#ffffff
    class publicI,apiI,dbI c4container
    style machine fill:none,stroke:#444444
    style docker fill:none,stroke:#444444
```

## Elements

| Element | Type | Technology | Responsibility |
|---------|------|------------|----------------|
| One machine | Deployment node | Docker Compose | Runs every part; a laptop or a server |
| Nginx | Reverse proxy | Nginx 1.28 | HTTPS, one host per site, sets the visitor's IP; the only part with open ports |
| Web API | Container | ASP.NET Core 10 image | Rules, pages and the nightly ledger check. Joins the `web` and `data` networks |
| database-setup | One-time container | Web API image | Updates the tables and creates the first accounts |
| database-user | One-time container | SQL Server image | Makes the limited login the API uses |
| backup | On request | SQL Server image | Saves the database to a file, with a check |
| Developer machine | Deployment node | .NET 10 SDK, Node.js 24 | Runs the API with `dotnet run` and the pages with `npm run dev` |
| Docker | Deployment node | Container runtime | Runs SQL Server; also used by the tests |

## Relationships

| From | To | Description | Protocol / technology |
|------|----|-------------|-----------------------|
| Browser | Nginx | Both hosts | HTTPS |
| Nginx | Web API | By host name; the public host gets the pages and `/api/v1/public/` only | HTTP inside the Docker network |
| Web API | Database | Connection string from user-secrets or the environment | SQL Server protocol (TCP) |
| Staff and Public Site | Web API | Base address by the `/api` rewrite of `npm run dev` | HTTP on a developer machine |

The demo is online. Vercel sends the pages, and `web/vercel.json` passes `/api` on to the API on Render ([ADR-0020](../adr/0020-api-on-render.md)).

**Evidence:** `deploy/docker-compose.yml`, `deploy/nginx/default.conf.template`, `README.md`, `src/CertVerify.Api/Properties/launchSettings.json`, `web/next.config.ts`, `web/package.json`
