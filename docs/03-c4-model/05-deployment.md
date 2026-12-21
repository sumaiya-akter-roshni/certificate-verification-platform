# C4 Deployment

How the platform runs today. For developers and operators. There are two ways: everything in Docker,
or the four .NET processes on a developer machine. No production server is set up yet; it would use
the Docker setup (`docs/12_Deployment.md` section 5).

## Everything in Docker

```mermaid
flowchart TB
    browser(["<b>Browser</b><br/>Verifier or Board staff"])
    subgraph host ["One machine [Deployment node: Docker Compose]"]
        nginxC["<b>Nginx</b><br/>[Reverse proxy, HTTPS]<br/>ports 80 and 443"]
        subgraph webnet ["Network: web"]
            publicC["<b>Public Portal</b><br/>[Container: Blazor]"]
            adminC["<b>Admin Portal</b><br/>[Container: Blazor]"]
            apiC["<b>Web API</b><br/>[Container: ASP.NET Core 10]<br/>also in network data"]
        end
        subgraph datanet ["Network: data"]
            workerC["<b>Worker</b><br/>[Container: .NET 10 Worker Service]"]
            setupC["<b>database-setup</b><br/>[Runs once, then stops]"]
            dbC[("<b>Database</b><br/>[Container: PostgreSQL 16]")]
        end
    end
    browser -->|"Opens the public or admin host<br/>[HTTPS]"| nginxC
    nginxC -->|"Public host<br/>[HTTP]"| publicC
    nginxC -->|"Admin host<br/>[HTTP]"| adminC
    nginxC -->|"Only /api/v1/public/<br/>[HTTP]"| apiC
    publicC -->|"Verifies<br/>[HTTP]"| apiC
    adminC -->|"Staff actions<br/>[HTTP]"| apiC
    apiC -->|"Reads and writes<br/>[TCP]"| dbC
    workerC -->|"Checks the ledger<br/>[TCP]"| dbC
    setupC -->|"Updates tables as owner<br/>[TCP]"| dbC

    classDef c4person fill:#08427b,stroke:#052e56,color:#ffffff
    classDef c4container fill:#438dd5,stroke:#2e6295,color:#ffffff
    class browser c4person
    class nginxC,publicC,adminC,apiC,workerC,setupC,dbC c4container
    style host fill:none,stroke:#444444
    style webnet fill:none,stroke:#444444,stroke-dasharray:5 5
    style datanet fill:none,stroke:#444444,stroke-dasharray:5 5
```

## Developer machine

```mermaid
flowchart TB
    subgraph machine ["Developer machine [Deployment node: .NET 10 SDK]"]
        adminI["<b>Admin Portal</b><br/>[Container: Blazor]<br/>localhost:7039"]
        publicI["<b>Public Portal</b><br/>[Container: Blazor]<br/>localhost:7171"]
        apiI["<b>Web API</b><br/>[Container: ASP.NET Core 10]<br/>localhost:7071"]
        workerI["<b>Worker</b><br/>[Container: .NET 10 Worker Service]"]
        subgraph docker ["Docker [Deployment node: container runtime]"]
            dbI[("<b>Database</b><br/>[Container: PostgreSQL 16]<br/>port 5432")]
        end
    end
    adminI -->|"Calls Api:BaseUrl<br/>[HTTPS]"| apiI
    publicI -->|"Calls Api:BaseUrl<br/>[HTTPS]"| apiI
    apiI -->|"Connects with ConnectionStrings:CertVerify<br/>[TCP]"| dbI
    workerI -->|"Connects with ConnectionStrings:CertVerify<br/>[TCP]"| dbI

    classDef c4person fill:#08427b,stroke:#052e56,color:#ffffff
    classDef c4system fill:#1168bd,stroke:#0b4884,color:#ffffff
    classDef c4container fill:#438dd5,stroke:#2e6295,color:#ffffff
    classDef c4component fill:#85bbf0,stroke:#5d82a8,color:#000000
    classDef c4external fill:#999999,stroke:#6b6b6b,color:#ffffff
    class adminI,publicI,apiI,workerI,dbI c4container
    style machine fill:none,stroke:#444444
    style docker fill:none,stroke:#444444
```

## Elements

| Element | Type | Technology | Responsibility |
|---------|------|------------|----------------|
| One machine | Deployment node | Docker Compose | Runs every part; a laptop or a server |
| Nginx | Reverse proxy | Nginx 1.28 | HTTPS, one host per site, sets the visitor's IP; the only part with open ports |
| database-setup | One-time container | Web API image | Updates the tables and creates the first accounts |
| Developer machine | Deployment node | .NET 10 SDK | Runs the four .NET processes with `dotnet run` |
| Docker | Deployment node | Container runtime | Runs PostgreSQL; also used by the tests |

## Relationships

| From | To | Description | Protocol / technology |
|------|----|-------------|-----------------------|
| Browser | Nginx | Both sites | HTTPS |
| Nginx | Admin Portal, Public Portal, Web API | By host name; of the API only `/api/v1/public/` | HTTP inside the Docker network |
| Admin Portal, Public Portal | Web API | Base address from `Api:BaseUrl` | HTTPS on a developer machine, HTTP inside the Docker network |
| Web API, Worker | Database | Connection string from user-secrets or the environment | PostgreSQL protocol |

**Evidence:** `deploy/docker-compose.yml`, `deploy/nginx/default.conf.template`, `README.md`, `src/CertVerify.Api/Properties/launchSettings.json`, `src/CertVerify.AdminPortal/appsettings.Development.json`
