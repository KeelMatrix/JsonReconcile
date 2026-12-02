# Contributing

Use the .NET SDK selected by `global.json` and PowerShell 7.4 or later. Set `KEELMATRIX_NO_TELEMETRY=1` for local builds, tests and samples. Run all commands from the repository root.

## Validation

```powershell
$env:KEELMATRIX_NO_TELEMETRY = '1'
dotnet test -c Release
./build/Validate.ps1
```

The validation script restores locked library and test dependencies, checks formatting, builds, tests, packs, inspects archives and runs isolated package consumers. On Windows it also tests the .NET Standard 2.0 asset on .NET Framework 4.8.1. Install the Framework 4.8.1 runtime on Windows.

Pull requests targeting `main` and pushes to `main` run this validation on Windows, Ubuntu and macOS. Each job checks the complete package, including its embedded icon. Ubuntu also runs the resource fixtures. You can start the same matrix manually in GitHub Actions.

The reference resource fixtures use two warm-ups and seven measured calls per workload. Run them with `./build/Validate.ps1 -MeasureResources` on a reference runner. Outputs are under the ignored `artifacts/` directory.

For the first release, `./build/Validate.ps1 -ReleaseTag v<version>` checks the tag against the package version and the latest dated changelog entry. Under `### Added`, include at least one capability bullet. An optional `Release status:` field accepts `Final`, `Finalized`, `Released`, or `Published`. The check reads the visible text of a paragraph or list item, so emphasis on the label or value has no effect. A standalone provisional marker such as `Draft` or `Pending` also stops validation. Review the capability descriptions against the package before tagging.

Describe what callers receive in the first release. For example, write “Preserves independent object edits.” The validator rejects obvious repair history such as “Fixed a bug that lost edits” or “The reconciler previously dropped edits” in the dated entry. Ordinary descriptions such as “Uses fixed limits” are valid. Review the wording even after the automated check passes.

## Making Changes

The shipping project and the package consumers share the version in `Directory.Build.props`. The public signatures are tracked beside the shipping project. For an intended addition, run `dotnet format analyzers src/KeelMatrix.JsonReconcile/KeelMatrix.JsonReconcile.csproj --diagnostics RS0016 --severity warn` and review the unshipped entries. Update the applicable contract, examples and tests with behavior changes.

Include a reproducible synthetic case and validation results with your pull request. Report vulnerabilities through the [Security Policy](SECURITY.md). The [Code of Conduct](CODE_OF_CONDUCT.md) applies to community participation.
