namespace KeelMatrix.JsonReconcile;

/// <summary>Stable rejection reason.</summary>
public enum JsonReconcileErrorCode
{
    /// <summary>Expected one well-formed UTF-8 JSON value.</summary>
    InvalidJson,
    /// <summary>An object repeats a decoded name.</summary>
    DuplicateProperty,
    /// <summary>Document exceeds its byte limit.</summary>
    InputBytes,
    /// <summary>Value is nested too deeply.</summary>
    Depth,
    /// <summary>Document exceeds its value count.</summary>
    Nodes,
    /// <summary>Numeric token is too long.</summary>
    NumberBytes,
    /// <summary>Explicit exponent exceeds its limit.</summary>
    NumberExponent,
    /// <summary>Conflict count exceeds the result limit.</summary>
    Conflicts,
    /// <summary>Aggregate result exceeds the byte limit.</summary>
    OutputBytes
}
