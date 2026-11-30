# KeelMatrix.JsonReconcile

Combine independent edits to a stale JSON document in .NET. Pass the original editing base, the proposed document and the document read from storage. The result contains an owned merged value, all conflicts, or a stable rejection reason.

## Install

```bash
dotnet add package KeelMatrix.JsonReconcile --version 0.1.0
```

## Quick Start

```csharp
using System;
using KeelMatrix.JsonReconcile;

var result = JsonReconciler.Reconcile(
    """{"title":"A","enabled":false}"""u8.ToArray(),
    """{"title":"B","enabled":false}"""u8.ToArray(),
    """{"title":"A","enabled":true}"""u8.ToArray());
if (result.Status == JsonReconcileStatus.Merged)
    Console.WriteLine(result.MergedValue.GetRawText());
// {"enabled":true,"title":"B"}
```

Arrays and strings compete as whole values. Conflicts distinguish absent members from JSON null. The conflict list keeps its entries and their order after return. Input, depth, node, numeric, conflict and aggregate output limits apply before results are exposed. For Rejected, inspect `Error.Code` and `Error.Input`. Keep input buffers stable for the call. Returned snapshots require no disposal. [Choosing a merge approach](https://github.com/KeelMatrix/JsonReconcile#choosing-a-merge-approach)

Before saving a clean merge, check the application's domain rules and permissions and use the concurrency token read with the current document. [Rules and limits](https://github.com/KeelMatrix/JsonReconcile/blob/main/docs/reconciliation.md) · [Conditional-save sample](https://github.com/KeelMatrix/JsonReconcile/tree/main/samples/ConditionalSave)

The package targets .NET 10 and .NET Standard 2.0. The shared usage client supports process opt-out with `KEELMATRIX_NO_TELEMETRY=1`. [Privacy](https://github.com/KeelMatrix/JsonReconcile/blob/main/PRIVACY.md)
