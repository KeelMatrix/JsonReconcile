namespace KeelMatrix.JsonReconcile;

/// <summary>Immutable resource limits for one reconciliation.</summary>
public sealed class JsonReconcileOptions
{
    internal static readonly JsonReconcileOptions Default = new();

    /// <summary>Sets inclusive limits. Each value must be positive and at most its default.</summary>
    public JsonReconcileOptions(
        int maxInputBytes = 1048576,
        int maxDepth = 64,
        int maxNodes = 65536,
        int maxNumberBytes = 4096,
        int maxAbsoluteExponent = 1000000,
        int maxConflicts = 4096,
        int maxOutputBytes = 4194304)
    {
        MaxInputBytes = Limit(maxInputBytes, 1048576, nameof(maxInputBytes));
        MaxDepth = Limit(maxDepth, 64, nameof(maxDepth));
        MaxNodes = Limit(maxNodes, 65536, nameof(maxNodes));
        MaxNumberBytes = Limit(maxNumberBytes, 4096, nameof(maxNumberBytes));
        MaxAbsoluteExponent = Limit(maxAbsoluteExponent, 1000000, nameof(maxAbsoluteExponent));
        MaxConflicts = Limit(maxConflicts, 4096, nameof(maxConflicts));
        MaxOutputBytes = Limit(maxOutputBytes, 4194304, nameof(maxOutputBytes));
    }

    /// <summary>Maximum UTF-8 bytes per document, including surrounding whitespace (default 1048576).</summary>
    public int MaxInputBytes { get; }

    /// <summary>Maximum nested value depth, with root depth zero (default 64).</summary>
    public int MaxDepth { get; }

    /// <summary>Maximum values per document, including the root (default 65536).</summary>
    public int MaxNodes { get; }

    /// <summary>Maximum bytes per numeric token (default 4096).</summary>
    public int MaxNumberBytes { get; }

    /// <summary>Maximum absolute explicit decimal exponent (default 1000000).</summary>
    public int MaxAbsoluteExponent { get; }

    /// <summary>Maximum conflicts per result (default 4096).</summary>
    public int MaxConflicts { get; }

    /// <summary>Maximum compact result accounting bytes, including metadata (default 4194304).</summary>
    public int MaxOutputBytes { get; }

    private static int Limit(int value, int ceiling, string name) =>
        value > 0 && value <= ceiling ? value : throw new ArgumentOutOfRangeException(name);
}
