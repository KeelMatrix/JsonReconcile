using System.Text;
using System.Text.Json;
using KeelMatrix.JsonReconcile;

Environment.SetEnvironmentVariable("KEELMATRIX_NO_TELEMETRY", "1");

// A server-owned editing session identifies this document, its editor, and the historical base.
var session = new EditingSession("alice", "schedule", Schedule(1, 9));
var proposed = Schedule(4, 9);
Check(Outcome.Saved, new Store(Schedule(1, 8)), proposed, saved: Schedule(4, 8));
Check(Outcome.Denied, new Store(Schedule(1, 8)), proposed, actor: "mallory");
Check(Outcome.Denied, new Store(Schedule(1, 8)), Schedule(4, 9, true));
Check(Outcome.Denied, new Store(Schedule(1, 8, true)), proposed);
Check(Outcome.Invalid, new Store(Schedule(1, 3)), proposed);
Check(Outcome.Invalid, new Store(Schedule(1, 8)), "{}");
Check(Outcome.Rejected, new Store(Schedule(1, 8)), "[");
Check(Outcome.Conflict, new Store(Schedule(2, 8)), proposed);
Check(Outcome.Saved, new Store(Schedule(1, 8)), proposed, saved: Schedule(4, 7), races: 1);
Check(Outcome.Reload, new Store(Schedule(1, 8)), proposed, races: 2);
Console.WriteLine("Conditional saves, authorization, validation and bounded retries passed.");

void Check(Outcome expected, Store store, string edit, string actor = "alice", string? saved = null, int races = 0)
{
    int attempts = 0;
    var result = Save(actor, session, store, Encoding.UTF8.GetBytes(edit), () =>
    {
        if (++attempts <= races) store.UpdateFromOtherEditor(Schedule(1, 8 - attempts));
    });
    var final = store.Read();
    if (result.Status != expected || attempts != (expected is Outcome.Saved or Outcome.Reload ? Math.Min(races + 1, 2) : 0)
        || final.Version != 1 + races + (expected == Outcome.Saved ? 1 : 0))
        throw new InvalidOperationException($"Unexpected save outcome {result.Status}.");
    if (expected == Outcome.Conflict && result.Conflicts?.Single().Path != "/start")
        throw new InvalidOperationException("Expected the authorized start field conflict.");
    if (expected == Outcome.Rejected && (result.Code, result.Input) != (JsonReconcileErrorCode.InvalidJson, JsonInputRole.Ours))
        throw new InvalidOperationException("Expected a stable rejection for the proposal.");
    if (saved != null && !JsonElement.DeepEquals(JsonElement.Parse(saved), JsonElement.Parse(final.Json)))
        throw new InvalidOperationException("A concurrent edit was lost.");
}

static SaveResult Save(string actor, EditingSession session, Store store, byte[] proposed, Action beforeWrite)
{
    if (actor != session.Editor || session.Document != store.Document) return new(Outcome.Denied);
    byte[] original = Encoding.UTF8.GetBytes(session.BaseJson);
    if (proposed.Length > 4096) return new(Outcome.Rejected, JsonReconcileErrorCode.InputBytes, JsonInputRole.Ours);
    using var editingBase = JsonDocument.Parse(original);
    try
    {
        using var proposal = JsonDocument.Parse(proposed);
        if (!ValidSchedule(proposal.RootElement)) return new(Outcome.Invalid);
        if (Locked(editingBase.RootElement) || Locked(proposal.RootElement)) return new(Outcome.Denied);
    }
    catch (JsonException)
    {
        return new(Outcome.Rejected, JsonReconcileErrorCode.InvalidJson, JsonInputRole.Ours);
    }

    for (int attempt = 0; attempt < 2; attempt++)
    {
        var current = store.Read();
        var result = JsonReconciler.Reconcile(original, proposed, Encoding.UTF8.GetBytes(current.Json));
        if (result.Error is { } error) return new(Outcome.Rejected, error.Code, error.Input);
        if (result.Status == JsonReconcileStatus.Conflict)
            return new(Outcome.Conflict, Conflicts: result.Conflicts.Where(c => c.Path is "/start" or "/end").ToArray());
        var candidate = result.MergedValue;
        if (!ValidSchedule(candidate)) return new(Outcome.Invalid);
        if (Locked(candidate)) return new(Outcome.Denied);

        beforeWrite(); // Test hook simulating another editor between read and commit.
        if (store.TrySave(current.Version, candidate.GetRawText())) return new(Outcome.Saved);
    }
    return new(Outcome.Reload);
}

static bool Locked(JsonElement value) => value.GetProperty("locked").GetBoolean();

static bool ValidSchedule(JsonElement value) => value.ValueKind == JsonValueKind.Object &&
    value.EnumerateObject().Count() == 3 &&
    value.TryGetProperty("locked", out var locked) && locked.ValueKind is JsonValueKind.True or JsonValueKind.False &&
    value.TryGetProperty("start", out var start) && start.ValueKind == JsonValueKind.Number && start.TryGetInt32(out int s) &&
    value.TryGetProperty("end", out var end) && end.ValueKind == JsonValueKind.Number && end.TryGetInt32(out int e) &&
    s >= 0 && s <= e;

static string Schedule(int start, int end, bool locked = false) => JsonSerializer.Serialize(new { start, end, locked });

internal enum Outcome { Saved, Rejected, Denied, Invalid, Conflict, Reload }
internal sealed record SaveResult(Outcome Status, JsonReconcileErrorCode? Code = null, JsonInputRole? Input = null,
    IReadOnlyList<JsonConflict>? Conflicts = null);
internal sealed record EditingSession(string Editor, string Document, string BaseJson);
internal sealed class Store(string initial)
{
    private readonly object gate = new();
    private (string Json, int Version) current = (initial, 1);
    public string Document => "schedule";
    public (string Json, int Version) Read() { lock (gate) return current; }

    public bool TrySave(int version, string json)
    {
        lock (gate)
        {
            if (version != current.Version) return false;
            current = (json, current.Version + 1);
            return true;
        }
    }

    public void UpdateFromOtherEditor(string json)
    {
        lock (gate) current = (json, current.Version + 1);
    }
}
