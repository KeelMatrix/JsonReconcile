namespace KeelMatrix.JsonReconcile;

/// <summary>Input identified by a validation error.</summary>
public enum JsonInputRole
{
    /// <summary>Authorized editing base.</summary>
    Base,
    /// <summary>Proposed document.</summary>
    Ours,
    /// <summary>Current document.</summary>
    Theirs
}
