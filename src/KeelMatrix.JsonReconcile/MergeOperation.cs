using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace KeelMatrix.JsonReconcile;

internal sealed class MergeOperation(JsonReconcileOptions limits) : IDisposable
{
    private static readonly JsonWriterOptions WriterOptions = new() { Encoder = JavaScriptEncoder.Default };
    private readonly List<string> path = new();
    private readonly List<PendingConflict> conflicts = new();
    private Utf8JsonWriter? conflictWriter;

    internal JsonReconcileResult Execute(JsonElement original, JsonElement ours, JsonElement theirs, out bool changed)
    {
        bool sidesEqual = Equal(ours, theirs);
        changed = !sidesEqual || !Equal(original, ours);
        var plan = sidesEqual ? new Selection(ours) : MergeDifferent(original, ours, theirs);
        if (conflicts.Count > 0)
        {
            var owned = new JsonConflict[conflicts.Count];
            for (int i = 0; i < owned.Length; i++)
                owned[i] = conflicts[i].Own();
            return new JsonReconcileResult(owned);
        }

        using var buffer = new MemoryStream();
        using var writer = new Utf8JsonWriter(buffer, WriterOptions);
        writer.WriteStartObject();
        writer.WriteString("status", "merged");
        writer.WritePropertyName("value");
        plan.WriteTo(writer);
        writer.WriteEndObject();
        writer.Flush();
        if (buffer.Length > limits.MaxOutputBytes)
            throw new Rejection(JsonReconcileErrorCode.OutputBytes);

        // Parse only after accounting. The envelope adds one container level.
        var reader = new Utf8JsonReader(buffer.GetBuffer().AsSpan(0, (int)buffer.Length),
            new JsonReaderOptions { MaxDepth = limits.MaxDepth + 2 });
        reader.Read(); // envelope
        reader.Read(); // status
        reader.Read(); // merged
        reader.Read(); // value
        reader.Read();
        return new JsonReconcileResult(JsonElement.ParseValue(ref reader));
    }

    private Selection MergeDifferent(JsonElement original, JsonElement ours, JsonElement theirs)
    {
        if (Equal(ours, original))
            return new Selection(theirs);
        if (Equal(theirs, original))
            return new Selection(ours);

        if (original.ValueKind == JsonValueKind.Object && ours.ValueKind == JsonValueKind.Object &&
            theirs.ValueKind == JsonValueKind.Object)
            return MergeObjects(original, ours, theirs);

        RecordConflict(original, ours, theirs);
        return default;
    }

    private Selection MergeObjects(JsonElement original, JsonElement ours, JsonElement theirs)
    {
        var members = new Dictionary<string, Members>(StringComparer.Ordinal);
        Index(original, JsonInputRole.Base);
        Index(ours, JsonInputRole.Ours);
        Index(theirs, JsonInputRole.Theirs);
        var names = members.Keys.ToArray();
        Array.Sort(names, StringComparer.Ordinal);
        var selected = new List<KeyValuePair<string, Selection>>();
        foreach (string name in names)
        {
            var states = members[name];
            path.Add(name);
            var child = Equal(states.Ours, states.Theirs)
                ? new Selection(states.Ours)
                : MergeDifferent(states.Base, states.Ours, states.Theirs);
            path.RemoveAt(path.Count - 1);
            if (child.IsPresent && conflicts.Count == 0)
                selected.Add(new(name, child));
        }
        return new Selection(default, selected);

        void Index(JsonElement obj, JsonInputRole role)
        {
            foreach (var member in obj.EnumerateObject())
            {
                string key = member.Name;
                members.TryGetValue(key, out var states);
                switch (role)
                {
                    case JsonInputRole.Base: states.Base = member.Value; break;
                    case JsonInputRole.Ours: states.Ours = member.Value; break;
                    case JsonInputRole.Theirs: states.Theirs = member.Value; break;
                }
                members[key] = states;
            }
        }
    }

    private static bool Equal(JsonElement left, JsonElement right)
    {
        if (left.ValueKind == JsonValueKind.Undefined || right.ValueKind == JsonValueKind.Undefined)
            return left.ValueKind == right.ValueKind;
        return JsonElement.DeepEquals(left, right);
    }

    private void RecordConflict(JsonElement original, JsonElement ours, JsonElement theirs)
    {
        if (conflicts.Count == limits.MaxConflicts)
            throw new Rejection(JsonReconcileErrorCode.Conflicts);

        var pointer = new StringBuilder();
        foreach (string segment in path)
            pointer.Append('/').Append(segment.Replace("~", "~0").Replace("/", "~1"));
        var item = new PendingConflict(pointer.ToString(), Classify(original, ours, theirs), original, ours, theirs);

        if (conflictWriter is null)
        {
            conflictWriter = new Utf8JsonWriter(Stream.Null, WriterOptions);
            conflictWriter.WriteStartObject();
            conflictWriter.WriteString("status", "conflict");
            conflictWriter.WriteStartArray("conflicts");
        }
        item.WriteTo(conflictWriter);
        // Include the two final delimiters. The writer accounts for separators and actual escaping.
        if (conflictWriter.BytesCommitted + conflictWriter.BytesPending + 2 > limits.MaxOutputBytes)
            throw new Rejection(JsonReconcileErrorCode.OutputBytes);
        conflictWriter.Flush();
        conflicts.Add(item);
    }

    private static JsonConflictKind Classify(JsonElement original, JsonElement ours, JsonElement theirs)
    {
        static JsonValueKind Kind(JsonElement value) =>
            value.ValueKind == JsonValueKind.False ? JsonValueKind.True : value.ValueKind;

        if (original.ValueKind == JsonValueKind.Undefined) return JsonConflictKind.AddAdd;
        if (ours.ValueKind == JsonValueKind.Undefined) return JsonConflictKind.DeleteEdit;
        if (theirs.ValueKind == JsonValueKind.Undefined) return JsonConflictKind.EditDelete;
        return Kind(original) == Kind(ours) && Kind(ours) == Kind(theirs) ? JsonConflictKind.Value : JsonConflictKind.Type;
    }

    public void Dispose() => conflictWriter?.Dispose();

    private struct Members
    {
        internal JsonElement Base, Ours, Theirs;
    }

    private readonly struct Selection(JsonElement value, List<KeyValuePair<string, Selection>>? children = null)
    {
        internal bool IsPresent => children is not null || value.ValueKind != JsonValueKind.Undefined;

        internal void WriteTo(Utf8JsonWriter writer)
        {
            if (children is null)
            {
                value.WriteTo(writer);
                return;
            }

            writer.WriteStartObject();
            foreach (var member in children)
            {
                writer.WritePropertyName(member.Key);
                member.Value.WriteTo(writer);
            }
            writer.WriteEndObject();
        }
    }

    private readonly struct PendingConflict(string path, JsonConflictKind kind, JsonElement original,
        JsonElement ours, JsonElement theirs)
    {
        internal JsonConflict Own() => new(path, kind, original, ours, theirs);

        internal void WriteTo(Utf8JsonWriter writer)
        {
            writer.WriteStartObject();
            writer.WriteString("path", path);
            writer.WriteString("kind", kind.ToString());
            WriteState("base", original);
            WriteState("ours", ours);
            WriteState("theirs", theirs);
            writer.WriteEndObject();

            void WriteState(string name, JsonElement value)
            {
                writer.WriteStartObject(name);
                bool present = value.ValueKind != JsonValueKind.Undefined;
                writer.WriteBoolean("present", present);
                if (present)
                {
                    writer.WritePropertyName("value");
                    value.WriteTo(writer);
                }
                writer.WriteEndObject();
            }
        }
    }
}
