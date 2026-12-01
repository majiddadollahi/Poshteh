# Tools

| Item | Purpose |
|---|---|
| `Poshteh.Identities.Design` | Design-time startup project for `dotnet ef` when adding Identities migrations. Never packed. Usage is in the `.csproj` comment and in `docs/identities/Identities-Migrations.md`. |
| `Test-TemplateMatrix.sh` | Generates, builds, tests and runs the four template variants (default and `--ModularMonolith`, each with and without `--with-identities`) against a local package feed. Set `POSHTEH_TEMPLATE_SQL` (a SQL Server connection string without a database) to also run each app. See `templates/Poshteh.Templates/README.md`. |

```bash
dotnet build Poshteh.slnx -c Release -p:PoshtehPackageOutputPath=/tmp/feed
bash tools/Test-TemplateMatrix.sh /tmp/feed /tmp/matrix
```

There is no CLI or analyzer tooling yet.
