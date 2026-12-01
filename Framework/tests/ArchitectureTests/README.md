# Architecture Tests

| Project | Checks |
|---|---|
| `Poshteh.Identities.ArchitectureTests` | `Poshteh.Identities.Contracts` depends only on `Poshteh.Core.Contract` and `Poshteh.Core.Domain`; the module's public surface is only registration and options; inner layers do not reference outer ones; no names from the old reference code leak into types or messages; every Identities command bypasses the host's Unit of Work |

The checks read the compiled assemblies by reflection; no extra library is used. They run with the rest of the
solution (`dotnet test Poshteh.slnx`) and in CI.

Dependency direction of the framework packages themselves is enforced by project references only.
