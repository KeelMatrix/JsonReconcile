# Contributing

Use the .NET SDK selected by `global.json` and PowerShell 7. Set `KEELMATRIX_NO_TELEMETRY=1` for local builds, tests and samples. Run all commands from the repository root.

## Validation

```powershell
$env:KEELMATRIX_NO_TELEMETRY = '1'
dotnet test -c Release
./build/Validate.ps1
```

The validation script restores locked library and test dependencies, checks formatting, builds, tests, packs, inspects archives and runs isolated package consumers. On Windows it also runs a .NET Framework 4.8.1 consumer. The SDK and Framework 4.8.1 runtime are required there. When the root icon is pending, use `./build/Validate.ps1 -DevelopmentPackage` to qualify the remaining package contents. Release validation always requires the embedded icon.

The reference resource fixtures use two warm-ups and seven measured calls per workload. Run them with `./build/Validate.ps1 -MeasureResources` on a reference runner. Outputs are under the ignored `artifacts/` directory.

## Making Changes

The public signatures are tracked beside the shipping project. For an intended addition, run `dotnet format analyzers src/KeelMatrix.JsonReconcile/KeelMatrix.JsonReconcile.csproj --diagnostics RS0016 --severity warn` and review the unshipped entries. Update the applicable contract, examples and tests with behavior changes.

Include a reproducible synthetic case and validation results with your pull request. Report vulnerabilities through the [Security Policy](SECURITY.md). The [Code of Conduct](CODE_OF_CONDUCT.md) applies to community participation.
