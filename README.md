# KeelMatrix.JsonReconcile

Keep independent JSON edits and surface genuine conflicts before saving. KeelMatrix.JsonReconcile compares an editing base, a proposed document, and the current document using bounded System.Text.Json semantics. Arrays are atomic; your application keeps authorization, validation, and conditional-write control.

## Install

```bash
dotnet add package KeelMatrix.JsonReconcile --version 0.1.0
```

## Quick Start

```csharp
using System;
using System.Text;
using KeelMatrix.JsonReconcile;

static byte[] Utf8(string value) => Encoding.UTF8.GetBytes(value);

var result = JsonReconciler.Reconcile(
    Utf8("""{"title":"A","enabled":false}"""),
    Utf8("""{"title":"B","enabled":false}"""),
    Utf8("""{"title":"A","enabled":true}"""));

if (result.Status == JsonReconcileStatus.Merged)
    Console.WriteLine(result.MergedValue.GetRawText());
// {"enabled":true,"title":"B"}
```

| Outcome | What to do |
| --- | --- |
| Merged | Validate the combined document, recheck permissions and save with the version read alongside the current document. |
| Conflict | Show authorized editors the conflicting paths and the base, proposed and current states. With base `{"n":0}`, proposed `{"n":1}` and current `{"n":2}`, the conflict is `Value` at `/n`. |
| Rejected | Inspect `Error.Code` and `Error.Input`. Base `1e1000001` exceeds the explicit exponent limit even when both other inputs equal zero. |

A result owns its JSON snapshots. Keep the three input buffers stable until return. Read `MergedValue` only for Merged. [Runnable quick start](samples/QuickStart/Program.cs)

## Conditional Saves

Load a trusted editing base, check editable fields and read the current document with its concurrency token. A merge can combine individually valid changes into an invalid document. Recheck the whole candidate and use the just-read token for the write. If another editor wins, repeat the read and reconciliation. The sample permits two attempts and exercises a race on both writes. In SQL use a version predicate, in EF use the original concurrency token for the current read, and in HTTP use the current ETag in `If-Match`. [Runnable conditional-save example](samples/ConditionalSave/Program.cs)

## Compatibility and Limits

The package supplies .NET 10 and .NET Standard 2.0 assets. .NET 10 on Windows, Linux and macOS and .NET Framework 4.8.1 on Windows are the qualification targets. NativeAOT, trimming, single-file, browser and mobile deployments are outside this release's qualification scope. Runtime or encoder updates can change exact output accounting near a byte limit.

Blunt stale-write rejection and reload work well for infrequent edits. JSON Patch and structural diff tools describe changes between documents. Choose three-way reconciliation when you have a trusted base and want to keep independent edits across two complete documents. [Merge rules, limits and error reference](docs/reconciliation.md)

## Privacy and Security

Conflict snapshots and paths can contain private document data. Restrict their display. The shared telemetry client receives meaningful-use notifications without document data. Set `KEELMATRIX_NO_TELEMETRY=1` before starting the process to opt out. [Privacy](PRIVACY.md) · [Security Policy](SECURITY.md)

## Contributing

[Development and validation](CONTRIBUTING.md) · [Changelog](CHANGELOG.md)

## License

[MIT](LICENSE)
