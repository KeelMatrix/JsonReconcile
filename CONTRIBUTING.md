# Contributing

Use the .NET SDK selected by `global.json` and PowerShell 7.4 or later. Set `KEELMATRIX_NO_TELEMETRY=1` for local builds, tests and samples. Run all commands from the repository root.

## Validation

```powershell
$env:KEELMATRIX_NO_TELEMETRY = '1'
dotnet test -c Release
./build/Validate.ps1
```

The validation script restores locked library and test dependencies, checks formatting, builds, tests, packs, inspects archives and runs isolated package consumers. On Windows it also tests the .NET Standard 2.0 asset on .NET Framework 4.8.1. Install the Framework 4.8.1 runtime on Windows.

The telemetry test runs the installed package in separate processes. It compares results with telemetry disabled and with a loopback server returning HTTP 503. A failed activation and retry must reach the server before the repeated merge or conflict. Rejected inputs and semantic no-ops must produce no requests. The test uses temporary state and checks requests and stored data for synthetic document content.

Pull requests targeting `main` and pushes to `main` run this validation on Windows, Ubuntu and macOS. Each job checks the complete package, including its embedded icon. Ubuntu also runs the resource fixtures. You can start the same matrix manually in GitHub Actions.

The reference resource fixtures use two warm-ups and seven measured calls per workload. Run them with `./build/Validate.ps1 -MeasureResources` on a reference runner. Outputs are under the ignored `artifacts/` directory.

Keep the unreleased badge, development notice and coming-soon installation heading in the root README throughout first-release review. After the candidate is accepted, remove the badge and notice, restore `## Install`, and finalize the dated `CHANGELOG.md` entry in the same pre-tag commit. Check the install command and affected links. Verify the pushed commit independently, confirm its CI passes and obtain release authorization for that commit before tagging.

Run `./build/Validate.ps1 -ReleaseTag v<version>` before tagging. The tag workflow runs the same check on its checkout. It rejects any remaining first-release marker in the root README or the README inside the package and checks the tag against the package version and the latest dated changelog entry. The check reads notices and headings in Markdown and HTML, including words formatted with emphasis or links. A coming-soon heading anywhere in either README still blocks the release when an Install heading is also present. Fenced code examples are excluded. If publication stops, check NuGet.org for the exact package and version. Restore the markers on `main` if the package is still unpublished. If it is published but unusable, document the installation problem.

Under `### Added`, include at least one capability bullet. An optional `Release status:` field accepts `Final`, `Finalized`, `Released`, or `Published`. The validator checks each visible line of prose for a status field or a standalone provisional marker such as `Draft` or `Pending`. A Markdown hard break or HTML `<br>` starts a new line within the paragraph. Emphasis on the label or value has no effect.

Describe what callers receive in the first release. For example, write “Preserves independent object edits.” The validator checks each paragraph, including paragraphs in list items, for obvious repair history such as “The JSON reconciler previously lost edits.” A Markdown line break can occur anywhere in that sentence. Capabilities can describe the pointer used to locate a conflict or an input value that changed from null to missing. Before tagging, read the complete entry and check each claim against the package.

## Making Changes

The shipping project and the package consumers share the version in `Directory.Build.props`. The public signatures are tracked beside the shipping project. For an intended addition, run `dotnet format analyzers src/KeelMatrix.JsonReconcile/KeelMatrix.JsonReconcile.csproj --diagnostics RS0016 --severity warn` and review the unshipped entries. Update the applicable contract, examples and tests with behavior changes.

Include a reproducible synthetic case and validation results with your pull request. Report vulnerabilities through the [Security Policy](SECURITY.md). The [Code of Conduct](CODE_OF_CONDUCT.md) applies to community participation.
