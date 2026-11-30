# Reconciliation Contract

This reference defines observable reconciliation behavior for 0.1.0. The API baseline records callable signatures. Review changes to semantics, numeric behavior, limits and ownership as compatibility changes alongside the behavior tests.

## Documents and Equality

Supply exactly one complete UTF-8 value per input. Surrounding JSON whitespace is allowed. Empty input, BOM, malformed UTF-8, unpaired surrogates, comments, trailing commas, multiple roots and non-JSON numbers yield `InvalidJson`. A repeated decoded property name in one object yields `DuplicateProperty`, including repetitions inside equal or otherwise unselected branches.

Names and strings compare ordinally. Object equality ignores property order. Array equality is positional. Numbers compare by exact decimal value within the accepted token and explicit-exponent limits. Thus `1.00` equals `1e0`, signed zero equals zero, `1e400` is admitted, and adjacent integers above 2⁵³ remain distinct. A selected value retains its number spelling and subtree member order. Whitespace and string escaping may change.

## Three-Way Selection

Apply these rules at the root and each visited member. Absence equals only absence.

1. Equal proposed and current states select the proposed state.
2. An unchanged proposed state selects the current state.
3. An unchanged current state selects the proposed state.
4. If all three states contain objects, reconcile their union of member names recursively. Omit selected absent members.
5. Otherwise record one conflict at this location.

| Kind | Unresolved case |
| --- | --- |
| AddAdd | Both sides added unequal values at a previously absent member, including new objects. |
| DeleteEdit | The proposed edit deletes a member changed in the current document. |
| EditDelete | The current document deletes a member changed by the proposed edit. |
| Type | The three present values span different JSON kinds. True and false are one boolean kind. |
| Value | The competing edits have the same atomic kind. Strings and arrays merge as whole values. |

Walk depth-first, ordering each union by decoded ordinal UTF-16 names. Reconstructed objects follow that order. Paths are RFC 6901 pointers. The empty string denotes the root. A slash alone denotes an empty member name. Escape tilde as `~0` and slash as `~1`.

## Results and Ownership

Merged exposes `MergedValue`. Conflict exposes a nonempty read-only list with path, kind and all three states. Each state has `IsPresent`, including true for a present JSON null. Rejected exposes `Error.Code` and nullable `Error.Input`. Other results have a null error. Other statuses have an empty conflict list. Reading an absent state's value or reading a merged value from another outcome throws `InvalidOperationException`.

Each call operates independently. Keep all buffers stable until return. Snapshots outlive the call and later buffer reuse. The entries and their order stay fixed across all public views of the conflict list. The library owns temporary documents and requires no caller disposal.

## Limits and Failures

Pass `new JsonReconcileOptions(maxInputBytes: 262_144, maxConflicts: 128)` to lower individual ceilings. Null options use the defaults. Each constructor argument is a positive integer at most its default. Invalid arguments throw `ArgumentOutOfRangeException` naming the parameter.

| Property | Inclusive default and maximum | Count / rejection code |
| --- | ---: | --- |
| MaxInputBytes | 1,048,576 | UTF-8 bytes per input including whitespace, InputBytes |
| MaxDepth | 64 | Root depth zero, plus one per nested value, Depth |
| MaxNodes | 65,536 | Values per input including root, excluding property names, Nodes |
| MaxNumberBytes | 4,096 | All bytes in a numeric token, NumberBytes |
| MaxAbsoluteExponent | 1,000,000 | Explicit exponent magnitude, NumberExponent. Leading zeros count toward token bytes. |
| MaxConflicts | 4,096 | Total result conflicts, Conflicts |
| MaxOutputBytes | 4,194,304 | Entire compact internal representation, OutputBytes |

After option construction, check all input lengths, scan strict encoding/tokens/depth/numbers, parse the documents, then inspect values and decoded duplicates. Each phase processes Base, Ours, Theirs in order. Every input validates before any equality shortcut. The first encountered violation in a phase ends the job. At each prospective conflict check count before bytes. Whole-result failures have null input and discard partial results.

Byte accounting uses compact System.Text.Json with its default encoder. A merged envelope includes the status and value. A conflict envelope includes the status, list, escaped pointer, kind and every presence marker and present snapshot. All punctuation counts. The result is accounted before taking owned snapshots. Exact byte limits near a boundary depend on the runtime, dependency version and default encoder. Your serialization can have a different byte length. The baseline uses System.Text.Json 10.0.15. Requalify numeric and encoder fixtures after updates.

## Saving

The engine performs a synchronous in-memory reconciliation. The application authenticates the editing base, enforces permissions and business invariants and conditionally saves against the current read. [Working conditional-save example](../samples/ConditionalSave/Program.cs)
