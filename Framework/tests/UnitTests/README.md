# Unit Tests

| Project | Covers |
|---|---|
| `Poshteh.Core.Domain.Tests` | Entity and aggregate equality and stable hashing, domain events, `ValueObject`, `Enumeration`, `StronglyTypedId`, `Result`/`Error` (including `ErrorType` inference), `Specification` |
| `Poshteh.Core.ApplicationService.Tests` | Dispatchers and pipeline behaviors, validation, Unit of Work rollback, registration idempotency, resx and JSON localization, `Poshteh.Endpoint.Api` (`BaseApiController`, `ApiResponse`, error-to-HTTP mapping, validation filter, `Accept-Language` middleware, `GlobalExceptionHandler`), Jalali calendar |
| `Poshteh.Identities.Tests` | Identities registration, API surface, password rules, resources |

## Coverage

```bash
dotnet test Poshteh.slnx -p:CollectCoverage=true
```

Coverlet writes a Cobertura report per test project to `artifacts/coverage/<project>/`. Test projects that own a core
package also enforce a minimum line coverage and fail below it (`PoshtehCoverageInclude` and
`PoshtehCoverageThreshold` in their `.csproj`; the shared settings are in `Directory.Build.targets`):

| Test project | Packages | Minimum line coverage |
|---|---|---|
| `Poshteh.Core.Domain.Tests` | `Poshteh.Core.Domain` | 70% |
| `Poshteh.Core.ApplicationService.Tests` | `Poshteh.Core.ApplicationService`, `Poshteh.Core.Calendar`, `Poshteh.Endpoint.Api` | 70% |
| `Poshteh.Infra.Data.Sql.Tests` | `Poshteh.Infra.Data.Sql.Command`, `Poshteh.Infra.Data.Sql.Query` | 70% |

`Poshteh.Core.Contract` and `Poshteh.Shared.Kernel` are almost only interfaces and are not gated.
