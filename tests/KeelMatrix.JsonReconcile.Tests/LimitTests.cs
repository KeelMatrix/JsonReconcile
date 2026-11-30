using System.Text;
using System.Text.Json;
using Xunit;
using static KeelMatrix.JsonReconcile.Tests.BehaviorTests;

namespace KeelMatrix.JsonReconcile.Tests;

public class LimitTests
{
    [Fact]
    public void DefaultDocumentAndConflictCountsHaveInclusiveCeilings()
    {
        string array = "[" + string.Join(",", Enumerable.Repeat("0", 65535)) + "]";
        Assert.Equal(JsonReconcileStatus.Merged, Merge(array.PadRight(1048576), "0", "0").Status);
        Reject(Merge(array.PadRight(1048577), "0", "0"), JsonReconcileErrorCode.InputBytes, JsonInputRole.Base);
        Reject(Merge(array.Insert(1, "0,"), "0", "0"), JsonReconcileErrorCode.Nodes, JsonInputRole.Base);
        string Object(int count, int value) => JsonSerializer.Serialize(Enumerable.Range(0, count)
            .ToDictionary(i => i.ToString(System.Globalization.CultureInfo.InvariantCulture), _ => value));
        Assert.Equal(4096, Merge(Object(4096, 0), Object(4096, 1), Object(4096, 2)).Conflicts.Count);
        Reject(Merge(Object(4097, 0), Object(4097, 1), Object(4097, 2)), JsonReconcileErrorCode.Conflicts, null);
    }

    [Fact]
    public void PrivateContentStaysInExplicitConflictSnapshots()
    {
        const string marker = "synthetic-private-content";
        string Doc(int n) => JsonSerializer.Serialize(new Dictionary<string, string> { [marker] = marker + n });
        var signals = new List<string>();
        JsonReconcileResult Job(string b, string o, string t) => JsonReconciler.Run(
            Bytes(b), Bytes(o), Bytes(t), new(), () => signals.Add("meaningful job"));
        var conflict = Assert.Single(Job(Doc(1), Doc(2), Doc(3)).Conflicts);
        Assert.Equal("/" + marker, conflict.Path);
        Assert.Equal(marker + 1, conflict.Base.Value.GetString());
        var rejected = Job(Doc(1) + "!", Doc(1), Doc(1));
        Reject(rejected, JsonReconcileErrorCode.InvalidJson, JsonInputRole.Base);
        Assert.DoesNotContain(marker, JsonSerializer.Serialize(rejected.Error));
        Assert.Equal(new[] { "meaningful job" }, signals);
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData("\ufeff0")]
    [InlineData("""{"x": [1,]}""")]
    [InlineData("/*x*/0")]
    [InlineData("0 1")]
    [InlineData("NaN")]
    [InlineData("+1")]
    [InlineData("""{"a":{"b":"\ud800"}}""")]
    [InlineData("""{"\udc00":0}""")]
    public void MalformedInputsRejectInAllRoles(string invalid)
    {
        foreach (var role in Enum.GetValues<JsonInputRole>())
        {
            var docs = new[] { Bytes("0"), Bytes("0"), Bytes("0") };
            docs[(int)role] = Bytes(invalid);
            Reject(JsonReconciler.Reconcile(docs[0], docs[1], docs[2]), JsonReconcileErrorCode.InvalidJson, role);
            docs[(int)role] = [34, 0xc0, 0x80, 34];
            Reject(JsonReconciler.Reconcile(docs[0], docs[1], docs[2]), JsonReconcileErrorCode.InvalidJson, role);
        }
    }

    [Fact]
    public void InputPhasesPrecedeShortcutsAndRespectInputOrder()
    {
        const string duplicate = """[{"a":0,"\u0061":1}]""";
        Reject(Merge(".", ".", "    ", new(maxInputBytes: 3)), JsonReconcileErrorCode.InputBytes, JsonInputRole.Theirs);
        Reject(Merge(duplicate, ".", "."), JsonReconcileErrorCode.InvalidJson, JsonInputRole.Ours);
        Reject(Merge(duplicate, duplicate, duplicate), JsonReconcileErrorCode.DuplicateProperty, JsonInputRole.Base);
        Reject(Merge("0", duplicate, duplicate), JsonReconcileErrorCode.DuplicateProperty, JsonInputRole.Ours);
        Reject(Merge("0", "0", duplicate), JsonReconcileErrorCode.DuplicateProperty, JsonInputRole.Theirs);
        Reject(Merge("[1,2]", "1e+1000001", "1e-1000001", new(maxNodes: 1)), JsonReconcileErrorCode.NumberExponent, JsonInputRole.Ours);
        Assert.Equal(JsonReconcileStatus.Merged, Merge("null", """[{"a":1},{"a":1}]""", "null").Status);
    }

    [Fact]
    public void LimitsAreInclusiveAndIndependent()
    {
        var small = new JsonReconcileOptions(maxInputBytes: 5, maxDepth: 1, maxNodes: 2);
        Assert.Equal("[0]", Merge("[0]  ", "[0]", "[0]", small).MergedValue.GetRawText());
        Reject(Merge("  [0] ", "0", "0", small), JsonReconcileErrorCode.InputBytes, JsonInputRole.Base);
        Reject(Merge("0", "[[0]]", "0", small), JsonReconcileErrorCode.Depth, JsonInputRole.Ours);
        Reject(Merge("0", "0", "[0,0]", small), JsonReconcileErrorCode.Nodes, JsonInputRole.Theirs);
        foreach (char sign in "+-")
        {
            string at = "1e" + sign + "0002";
            Assert.Equal(at, Merge("0", at, "0", new(maxNumberBytes: 7, maxAbsoluteExponent: 2)).MergedValue.GetRawText());
            Reject(Merge("0", at, "0", new(maxNumberBytes: 6)), JsonReconcileErrorCode.NumberBytes, JsonInputRole.Ours);
            Reject(Merge("0", at, "0", new(maxAbsoluteExponent: 1)), JsonReconcileErrorCode.NumberExponent, JsonInputRole.Ours);
        }
        string longNumber = "1e" + new string('0', 4093) + "1";
        Assert.Equal(longNumber, Merge("10", longNumber, "10.0").MergedValue.GetRawText());
        Reject(Merge(longNumber + "0", "0", "0"), JsonReconcileErrorCode.NumberBytes, JsonInputRole.Base);
        Reject(Merge("""{"hidden":10e2147483647}""", "1e-2147483648", "0"), JsonReconcileErrorCode.NumberExponent, JsonInputRole.Base);
        string nested = new string('[', 64) + "{}" + new string(']', 64);
        Assert.Equal(nested, Merge("null", nested, "null").MergedValue.GetRawText());
        Reject(Merge("[" + nested + "]", "0", "0"), JsonReconcileErrorCode.Depth, JsonInputRole.Base);
    }

    [Fact]
    public void SevenOptionsRejectEveryOutOfRangeArgumentWithItsName()
    {
        var ctor = Assert.Single(typeof(JsonReconcileOptions).GetConstructors());
        var parameters = ctor.GetParameters();
        int[] maxima = [1048576, 64, 65536, 4096, 1000000, 4096, 4194304];
        Assert.Equal(maxima.Length, parameters.Length);
        for (int i = 0; i < maxima.Length; i++)
        {
            var name = parameters[i].Name!;
            var property = typeof(JsonReconcileOptions).GetProperty(char.ToUpperInvariant(name[0]) + name[1..])!;
            Assert.Equal(maxima[i], property.GetValue(new JsonReconcileOptions()));
            foreach (int invalid in new[] { 0, -1, maxima[i] + 1 })
            {
                object[] args = maxima.Cast<object>().ToArray();
                args[i] = invalid;
                var outer = Assert.Throws<System.Reflection.TargetInvocationException>(() => ctor.Invoke(args));
                Assert.Equal(name, Assert.IsType<ArgumentOutOfRangeException>(outer.InnerException).ParamName);
            }
        }
    }

    [Fact]
    public void ResultWriterCountsEveryByteIncludingEscapedPointersAndAbsentStates()
    {
        string key = "~/😀<\"", escaped = JsonSerializer.Serialize(key), path = "/~0~1😀<\"";
        string b = """{"gone":null}""";
        string o = "{" + escaped + ":1.00}";
        string t = "{" + escaped + ":false,\"gone\":[0]}";
        var entries = new object[] {
            new { path = "/gone", kind = "DeleteEdit", @base = new { present = true, value = (string?)null },
                ours = new { present = false }, theirs = new { present = true, value = new[] { 0 } } },
            new { path, kind = "AddAdd", @base = new { present = false },
                ours = new { present = true, value = JsonDocument.Parse("1.00").RootElement },
                theirs = new { present = true, value = false } }
        };
        int budget = JsonSerializer.SerializeToUtf8Bytes(new { status = "conflict", conflicts = entries }).Length;
        Assert.Equal(2, Merge(b, o, t, new(maxOutputBytes: budget, maxConflicts: 2)).Conflicts.Count);
        Reject(Merge(b, o, t, new(maxOutputBytes: budget - 1)), JsonReconcileErrorCode.OutputBytes, null);
        Reject(Merge(b, o, t, new(maxOutputBytes: budget - 1, maxConflicts: 1)), JsonReconcileErrorCode.Conflicts, null);
        budget = JsonSerializer.SerializeToUtf8Bytes(new { status = "merged", value = key }).Length;
        Assert.Equal(key, Merge("null", escaped, "null", new(maxOutputBytes: budget)).MergedValue.GetString());
        Reject(Merge("null", escaped, "null", new(maxOutputBytes: budget - 1)), JsonReconcileErrorCode.OutputBytes, null);
    }
}
