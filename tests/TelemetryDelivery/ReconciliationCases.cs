using System.Text;
using System.Text.Json;
using KeelMatrix.JsonReconcile;
using static KeelMatrix.JsonReconcile.JsonReconcileStatus;

internal static class ReconciliationCases
{
    internal static object[] Run(string scenario) => scenario switch
    {
        "Merged" =>
        [
            Check(Merged,
                """{"privateKeyZ9":"baseZ9","count":0}""",
                """{"privateKeyZ9":"secretTokenZ9","count":0}""",
                """{"privateKeyZ9":"baseZ9","count":1.00}""")
        ],
        "Conflict" =>
        [
            Check(Conflict,
                """{"d":null,"e":1,"privateKeyZ9~/":[0],"t":1}""",
                """{"a":null,"e":2,"privateKeyZ9~/":["secretTokenZ9"],"t":{}}""",
                """{"a":"documentIdZ9","d":false,"privateKeyZ9~/":[3],"t":2}""")
        ],
        "Controls" =>
        [
            Check(Merged,
                """{"privateKeyZ9":"secretTokenZ9","n":1}""",
                """{ "n":1e0, "privateKeyZ9":"secretTokenZ9" }""",
                """{"privateKeyZ9":"secretTokenZ9","n":1.00}"""),
            Check(Rejected, """{"privateKeyZ9":""", "0", "0"),
            Check(Rejected, "0", """{"privateKeyZ9":1,"privateKeyZ9":2}""", "0"),
            Check(Rejected, "0", "0", """{"privateKeyZ9":1e1000001}"""),
            Check(Rejected, "0", "1", "0", new(maxOutputBytes: 1))
        ],
        _ => throw new ArgumentException("Unknown reconciliation case.")
    };

    internal static void CheckPrivacy(string capture)
    {
        foreach (string marker in new[] { "privateKeyZ9", "secretTokenZ9", "documentIdZ9", "baseZ9" })
            if (capture.Contains(marker, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Document content reached telemetry.");
    }

    private static object Check(JsonReconcileStatus expected, string original, string ours, string theirs,
        JsonReconcileOptions? options = null)
    {
        // Any exception escaping Reconcile is a failure, even if both modes throw.
        var result = JsonReconciler.Reconcile(Encoding.UTF8.GetBytes(original), Encoding.UTF8.GetBytes(ours),
            Encoding.UTF8.GetBytes(theirs), options);
        if (result.Status != expected ||
            (expected == Conflict && result.Conflicts.Select(c => c.Kind).Distinct().Count() != 5) ||
            (expected == Rejected && result.Error is null))
            throw new InvalidOperationException($"Expected a complete {expected} result.");

        return new
        {
            result.Status,
            MergedValue = ReadValue(expected == Merged, () => result.MergedValue),
            Conflicts = result.Conflicts.Select(c => new
            {
                c.Path,
                c.Kind,
                Base = Snapshot(c.Base),
                Ours = Snapshot(c.Ours),
                Theirs = Snapshot(c.Theirs)
            }).ToArray(),
            result.Error
        };
    }

    private static object Snapshot(JsonValueState state) =>
        new { state.IsPresent, Value = ReadValue(state.IsPresent, () => state.Value) };

    private static object ReadValue(bool present, Func<JsonElement> read)
    {
        try
        {
            var value = read();
            if (present)
                return value.GetRawText();
        }
        catch (InvalidOperationException error) when (!present && error.GetType() == typeof(InvalidOperationException))
        {
            return new { Exception = error.GetType().FullName, error.Message };
        }
        throw new InvalidOperationException("An unavailable value was readable.");
    }
}
