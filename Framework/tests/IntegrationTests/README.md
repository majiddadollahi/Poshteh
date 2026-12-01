# Integration Tests

| Project | What it covers | Databases |
|---|---|---|
| `Poshteh.Infra.Data.Sql.Tests` | Unit of Work, Audit, optimistic concurrency, `ReadRepository`, the transactional Outbox (delivery, two concurrent processors, restart, retry/backoff, dead-lettering, leases, retention, allowlist) | SQLite (always), SQL Server and PostgreSQL |
| `Poshteh.Identities.IntegrationTests` | The Identities module end to end over HTTP, including the T1/T2 security tests (escalation, enumeration timing, self-service email, profile URL, self password reset) | SQL Server |

## Where the databases come from

`../Shared/DatabaseServers.cs` (linked into both projects) picks, per provider:

1. a connection string **without a database name** from the environment:
   - SQL Server: `POSHTEH_SQL` (or `POSHTEH_IDENTITIES_SQL`)
   - PostgreSQL: `POSHTEH_POSTGRES`
2. otherwise a **Testcontainers** container (`mcr.microsoft.com/mssql/server:2022-latest`, `postgres:18`), started
   once per test run and removed when the run ends. Requires Docker with Linux containers.

Every test creates its own database on that server and drops it afterwards, so runs never share state.

Without either, the database tests are reported as **Skipped** with the reason. With `POSHTEH_REQUIRE_DATABASES=1`
(set in CI) they run anyway and fail, so a misconfigured pipeline cannot pass by skipping them.

```bash
# Docker running: nothing else needed
dotnet test Poshteh.slnx

# or an existing server
export POSHTEH_SQL="Server=localhost,1433;User Id=sa;Password=...;TrustServerCertificate=true"
export POSHTEH_POSTGRES="Host=localhost;Username=postgres;Password=..."
dotnet test Poshteh.slnx
```

CI (`.github/workflows/ci.yml`) runs SQL Server and PostgreSQL as service containers and passes them through these
variables.
