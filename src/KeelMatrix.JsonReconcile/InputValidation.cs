using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;

namespace KeelMatrix.JsonReconcile;

internal sealed class Rejection(JsonReconcileErrorCode code, JsonInputRole? input = null) : Exception
{
    internal JsonReconcileError Error { get; } = new(code, input);
}

internal static class InputValidation
{
    private static readonly UTF8Encoding StrictUtf8 = new(false, true);

    internal static void Scan(ReadOnlyMemory<byte> input, JsonInputRole role, JsonReconcileOptions limits)
    {
        try
        {
            if (!MemoryMarshal.TryGetArray(input, out ArraySegment<byte> bytes))
                bytes = new(input.ToArray());
            StrictUtf8.GetCharCount(bytes.Array ?? Array.Empty<byte>(), bytes.Offset, bytes.Count);

            // Leave headroom so our depth check identifies the first out-of-range value.
            var reader = new Utf8JsonReader(input.Span, new JsonReaderOptions { MaxDepth = limits.MaxDepth + 2 });
            while (reader.Read())
            {
                if (reader.TokenType is JsonTokenType.EndArray or JsonTokenType.EndObject or JsonTokenType.PropertyName)
                {
                    if (reader.TokenType == JsonTokenType.PropertyName && reader.ValueIsEscaped)
                        _ = reader.GetString();
                    continue;
                }

                if (reader.CurrentDepth > limits.MaxDepth)
                    throw new Rejection(JsonReconcileErrorCode.Depth, role);
                if (reader.TokenType == JsonTokenType.Number)
                    CheckNumber(reader.ValueSpan, role, limits);
                if (reader.TokenType == JsonTokenType.String && reader.ValueIsEscaped)
                    _ = reader.GetString(); // Forces validation of escaped surrogate pairs.
            }

            if (reader.TokenType == JsonTokenType.None)
                throw new Rejection(JsonReconcileErrorCode.InvalidJson, role);
        }
        catch (Exception ex) when (ex is JsonException or DecoderFallbackException or InvalidOperationException)
        {
            throw new Rejection(JsonReconcileErrorCode.InvalidJson, role);
        }
    }

    private static void CheckNumber(ReadOnlySpan<byte> token, JsonInputRole role, JsonReconcileOptions limits)
    {
        if (token.Length > limits.MaxNumberBytes)
            throw new Rejection(JsonReconcileErrorCode.NumberBytes, role);

        int marker = token.IndexOfAny((byte)'e', (byte)'E');
        if (marker < 0)
            return;

        int start = marker + 1;
        if (token[start] is (byte)'+' or (byte)'-')
            start++;
        int magnitude = 0;
        for (int i = start; i < token.Length; i++)
        {
            // Previous iterations stop at a ceiling of at most one million.
            magnitude = magnitude * 10 + token[i] - '0';
            if (magnitude > limits.MaxAbsoluteExponent)
                throw new Rejection(JsonReconcileErrorCode.NumberExponent, role);
        }
    }

    internal static JsonDocument Parse(ReadOnlyMemory<byte> input, JsonInputRole role, JsonReconcileOptions limits)
    {
        try
        {
            return JsonDocument.Parse(input, new JsonDocumentOptions { MaxDepth = limits.MaxDepth + 1 });
        }
        catch (JsonException)
        {
            throw new Rejection(JsonReconcileErrorCode.InvalidJson, role);
        }
    }

    internal static void Inspect(JsonElement value, JsonInputRole role, ref int remaining)
    {
        if (--remaining < 0)
            throw new Rejection(JsonReconcileErrorCode.Nodes, role);
        if (value.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in value.EnumerateArray())
                Inspect(item, role, ref remaining);
        }
        else if (value.ValueKind == JsonValueKind.Object)
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var member in value.EnumerateObject())
            {
                if (!seen.Add(member.Name))
                    throw new Rejection(JsonReconcileErrorCode.DuplicateProperty, role);
                Inspect(member.Value, role, ref remaining);
            }
        }
    }
}
