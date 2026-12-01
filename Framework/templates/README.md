# Templates

`Poshteh.Templates/` contains the `dotnet new` template package for applications built on the Poshteh
framework:

| Template | Short name | Identity |
|---|---|---|
| Poshteh Application | `poshteh` | `Poshteh.Templates.Application` |

```powershell
dotnet new install Poshteh.Templates
dotnet new poshteh -n Mahtab
dotnet new poshteh -n Shop --ModularMonolith --with-identities
```

See [Poshteh.Templates/README.md](Poshteh.Templates/README.md) for parameters, packaging and maintenance, and
`../tools/Test-TemplateMatrix.sh` for the automated check of all variants.
