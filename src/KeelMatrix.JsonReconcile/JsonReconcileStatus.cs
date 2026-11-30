namespace KeelMatrix.JsonReconcile;

/// <summary>Outcome of a reconciliation.</summary>
public enum JsonReconcileStatus
{
    /// <summary>An owned candidate is available.</summary>
    Merged,
    /// <summary>Concurrent edits require a decision.</summary>
    Conflict,
    /// <summary>An input or result exceeded the admitted domain.</summary>
    Rejected
}
