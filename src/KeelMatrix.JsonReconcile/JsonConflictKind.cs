namespace KeelMatrix.JsonReconcile;

/// <summary>Reason the two edits could not be combined.</summary>
public enum JsonConflictKind
{
    /// <summary>The sides added different values.</summary>
    AddAdd,
    /// <summary>Ours removed a member changed by theirs.</summary>
    DeleteEdit,
    /// <summary>Theirs removed a member changed by ours.</summary>
    EditDelete,
    /// <summary>Divergent values of the same atomic kind.</summary>
    Value,
    /// <summary>Divergent present values span different JSON kinds.</summary>
    Type
}
