using System.Collections;
using System.Collections.ObjectModel;
using System.Text.Json;

namespace KeelMatrix.JsonReconcile;

/// <summary>One complete outcome, owning all returned JSON for its managed lifetime.</summary>
public sealed class JsonReconcileResult
{
    private readonly JsonElement value;

    internal JsonReconcileResult(JsonElement merged)
    {
        Status = JsonReconcileStatus.Merged;
        value = merged;
    }

    internal JsonReconcileResult(JsonConflict[] conflicts)
    {
        Status = JsonReconcileStatus.Conflict;
        Conflicts = new ConflictList(conflicts);
    }

    internal JsonReconcileResult(JsonReconcileError error)
    {
        Status = JsonReconcileStatus.Rejected;
        Error = error;
    }

    /// <summary>Indicates which outcome is available.</summary>
    public JsonReconcileStatus Status { get; }

    /// <summary>Owned candidate document. Throws <see cref="InvalidOperationException"/> unless merged.</summary>
    public JsonElement MergedValue => Status == JsonReconcileStatus.Merged ? value : throw new InvalidOperationException();

    /// <summary>Immutable list of conflicts in traversal order. Empty for other outcomes.</summary>
    public IReadOnlyList<JsonConflict> Conflicts { get; } = ConflictList.EmptyList;

    /// <summary>Rejection reason, available only for a rejected outcome.</summary>
    public JsonReconcileError? Error { get; }

    private sealed class ConflictList(JsonConflict[] entries) : ReadOnlyCollection<JsonConflict>(entries), ICollection
    {
        internal static readonly ConflictList EmptyList = new(Array.Empty<JsonConflict>());

        // ReadOnlyCollection forwards this property to its backing collection.
        object ICollection.SyncRoot => this;
    }
}

/// <summary>Content-free error identifying a rejected input or a whole-result limit.</summary>
public sealed class JsonReconcileError
{
    internal JsonReconcileError(JsonReconcileErrorCode code, JsonInputRole? input) => (Code, Input) = (code, input);

    /// <summary>Stable reason for the rejection.</summary>
    public JsonReconcileErrorCode Code { get; }

    /// <summary>Offending input, or null for a whole-result limit.</summary>
    public JsonInputRole? Input { get; }
}

/// <summary>An incompatible edit at one RFC 6901 pointer.</summary>
public sealed class JsonConflict
{
    internal JsonConflict(string path, JsonConflictKind kind, JsonElement original, JsonElement ours, JsonElement theirs)
    {
        Path = path;
        Kind = kind;
        Base = new(original);
        Ours = new(ours);
        Theirs = new(theirs);
    }

    /// <summary>JSON pointer, empty for a root conflict.</summary>
    public string Path { get; }

    /// <summary>Classification of this conflict.</summary>
    public JsonConflictKind Kind { get; }

    /// <summary>Editing-base member state.</summary>
    public JsonValueState Base { get; }

    /// <summary>Proposed member state.</summary>
    public JsonValueState Ours { get; }

    /// <summary>Current member state.</summary>
    public JsonValueState Theirs { get; }
}

/// <summary>An owned JSON value or an absent object member.</summary>
public sealed class JsonValueState
{
    private readonly JsonElement value;

    internal JsonValueState(JsonElement source)
    {
        if (source.ValueKind != JsonValueKind.Undefined)
            value = source.Clone();
    }

    /// <summary>True for every present JSON kind, including null.</summary>
    public bool IsPresent => value.ValueKind != JsonValueKind.Undefined;

    /// <summary>Owned snapshot. Throws <see cref="InvalidOperationException"/> for an absent member.</summary>
    public JsonElement Value => IsPresent ? value : throw new InvalidOperationException();
}
