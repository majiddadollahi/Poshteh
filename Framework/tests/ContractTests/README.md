# Contract Tests

| Project | Checks |
|---|---|
| `Poshteh.Identities.ContractTests` | A sample module (`SampleOrdersModule`) that references only `Poshteh.Identities.Contracts` has no EF Core or ASP.NET Core Identity dependency, works against fakes of the contracts, and can declare its own permission catalog |

These tests guard what other modules can rely on when they consume `Poshteh.Identities.Contracts`.

`Poshteh.Testing.Kit`, meant to provide reusable contract-test bases, has no code yet and is not packed.
