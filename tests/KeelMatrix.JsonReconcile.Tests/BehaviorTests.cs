using System.Globalization;
using System.Text;
using System.Text.Json;
using Xunit;

namespace KeelMatrix.JsonReconcile.Tests;

public class BehaviorTests
{
    internal static byte[] Bytes(string json) => Encoding.UTF8.GetBytes(json);
    internal static JsonReconcileResult Merge(string b, string o, string t, JsonReconcileOptions? limits = null) =>
        JsonReconciler.Reconcile(Bytes(b), Bytes(o), Bytes(t), limits);

    internal static void Reject(JsonReconcileResult result, JsonReconcileErrorCode code, JsonInputRole? input)
    {
        Assert.Equal(JsonReconcileStatus.Rejected, result.Status);
        Assert.Equal(code, result.Error!.Code);
        Assert.Equal(input, result.Error.Input);
        Assert.Empty(result.Conflicts);
        Assert.Throws<InvalidOperationException>(() => result.MergedValue);
    }

    [Fact]
    public void IndependentEditsKeepSelectedSubtreeOrderAndNumberSpelling()
    {
        var result = Merge("""{"title":"A","on":false}""",
            """{"title":"B","on":false,"sub":{"z":1e2,"a":0}}""", """{"on":true,"title":"A"}""");
        Assert.Equal("""{"on":true,"sub":{"z":1e2,"a":0},"title":"B"}""", result.MergedValue.GetRawText());
        Assert.Null(result.Error);
        Assert.Empty(result.Conflicts);
    }

    [Fact]
    public void PresenceAndSwapLawsCoverEveryTriple()
    {
        string?[] states = [null, "null", "true", "false", "0", "\"s\"", "[1]", """{"x":1}"""];
        static string Doc(string? value) => value is null ? "{}" : "{\"v\":" + value + "}";
        foreach (var b in states)
            foreach (var o in states)
                foreach (var t in states)
                {
                    var result = Merge(Doc(b), Doc(o), Doc(t));
                    if (o == t || b == t || b == o)
                    {
                        Assert.Equal(Doc(o == t || b == t ? o : t), result.MergedValue.GetRawText());
                        continue;
                    }

                    var conflict = Assert.Single(result.Conflicts);
                    Assert.Null(result.Error);
                    Assert.Throws<InvalidOperationException>(() => result.MergedValue);
                    Assert.Equal("/v", conflict.Path);
                    static char Kind(string s) => s is "true" or "false" ? 'b' : s[0];
                    var expected = b == null ? JsonConflictKind.AddAdd : o == null ? JsonConflictKind.DeleteEdit
                        : t == null ? JsonConflictKind.EditDelete : Kind(b) == Kind(o) && Kind(o) == Kind(t)
                        ? JsonConflictKind.Value : JsonConflictKind.Type;
                    Assert.Equal(expected, conflict.Kind);
                    CheckState(b, conflict.Base);
                    CheckState(o, conflict.Ours);
                    CheckState(t, conflict.Theirs);
                }
    }

    private static void CheckState(string? expected, JsonValueState actual)
    {
        Assert.Equal(expected != null, actual.IsPresent);
        if (expected == null)
            Assert.Throws<InvalidOperationException>(() => actual.Value);
        else
            Assert.Equal(expected, actual.Value.GetRawText());
    }

    [Theory]
    [InlineData("{}", """{"v":{"x":0}}""", """{"v":{"y":0}}""", "/v", JsonConflictKind.AddAdd)]
    [InlineData("""{"v":{"a":0,"b":0}}""", "{}", """{"v":{"a":1,"b":1}}""", "/v", JsonConflictKind.DeleteEdit)]
    [InlineData("[]", "[1]", "[2]", "", JsonConflictKind.Value)]
    [InlineData("\"ab\"", "\"Ab\"", "\"aB\"", "", JsonConflictKind.Value)]
    [InlineData("null", "false", "true", "", JsonConflictKind.Type)]
    public void AtomicBoundaries(string b, string o, string t, string path, JsonConflictKind kind)
    {
        var conflict = Assert.Single(Merge(b, o, t).Conflicts);
        Assert.Equal((path, kind), (conflict.Path, conflict.Kind));
    }

    [Fact]
    public void PointersUseDepthFirstDecodedOrdinalNames()
    {
        string Doc(int n) => $$"""{"~":{{n}},"/":{"~a/b":{{n}}},"0":{{n}},"":{{n}},"\uE000":{{n}},"😀":{{n}}}""";
        Assert.Equal(new[] { "/", "/~1/~0a~1b", "/0", "/~0", "/😀", "/\uE000" },
            Merge(Doc(0), Doc(1), Doc(2)).Conflicts.Select(c => c.Path));
    }

    [Fact]
    public void SnapshotsSurviveReusedBuffersAndCollectionsRejectMutation()
    {
        var buffers = new[] { Bytes("""{"a":null}"""), Bytes("{}"), Bytes("""{"a":"s"}""") };
        var result = JsonReconciler.Reconcile(buffers[0], buffers[1], buffers[2]);
        var clean = JsonReconciler.Reconcile(buffers[0], buffers[0], buffers[2]);
        foreach (var data in buffers) Array.Fill(data, (byte)'x');
        var conflict = Assert.Single(result.Conflicts);
        Assert.Throws<NotSupportedException>(() => ((IList<JsonConflict>)result.Conflicts).Clear());
        CheckState("null", conflict.Base);
        CheckState(null, conflict.Ours);
        CheckState("\"s\"", conflict.Theirs);
        Assert.Equal("s", clean.MergedValue.GetProperty("a").GetString());
    }

    [Fact]
    public void ConcurrentCallsHaveIndependentState() =>
        Parallel.For(0, 256, i => Assert.Equal(i, Merge("null", "null", i.ToString(CultureInfo.InvariantCulture)).MergedValue.GetInt32()));

    [Theory]
    [InlineData("fr-FR")]
    [InlineData("tr-TR")]
    public void NumericDomainAndMeaningfulUsageAreCultureIndependent(string culture)
    {
        var previous = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo(culture);
            int calls = 0;
            JsonReconcileResult Job(string b, string o, string t) =>
                JsonReconciler.Run(Bytes(b), Bytes(o), Bytes(t), new(), () => calls++);
            Assert.Equal("1.0", Job("1", "1.0", "1e0").MergedValue.GetRawText());
            Assert.Equal("-0e400", Job("0", "-0e400", "0.00").MergedValue.GetRawText());
            Assert.Equal("1e400", Job("10e399", "1e400", "100e398").MergedValue.GetRawText());
            Assert.Equal(JsonReconcileStatus.Merged, Job("""{"b":1,"a":[0]}""", """{"a":[-0],"b":1.0}""", """{ "b":1,"a":[0]}""").Status);
            Reject(Job("1e2147483648", "0", "0"), JsonReconcileErrorCode.NumberExponent, JsonInputRole.Base);
            Assert.Equal(0, calls);

            Assert.Single(Job("0", "9007199254740992", "9007199254740993").Conflicts);
            Assert.Equal("1e1000000", Job("0", "1e1000000", "10e999999").MergedValue.GetRawText());
            Assert.Equal("1e-1000000", Job("0", "1e-1000000", "0.1e-999999").MergedValue.GetRawText());
            Assert.Equal(3, calls);
        }
        finally { CultureInfo.CurrentCulture = previous; }
    }

    [Fact]
    public void SeededReordersAndIndependentUpdatesMatchExpectedObjects()
    {
        var random = new Random(73);
        for (int i = 0; i < 128; i++)
        {
            int[] keys = Enumerable.Range(0, 12).ToArray();
            string Doc(int first, int second) => JsonSerializer.Serialize(keys.OrderBy(_ => random.Next())
                .ToDictionary(k => $"k{k}", k => k == first || k == second ? i + 1 : 0));
            string b = Doc(-1, -1), o = Doc(1, -1), t = Doc(-1, 2), expected = Doc(1, 2);
            using var expectedDoc = JsonDocument.Parse(expected);
            foreach (var result in new[] { Merge(b, o, t), Merge(b, t, o) })
                Assert.True(JsonElement.DeepEquals(expectedDoc.RootElement, result.MergedValue));
        }
    }
}
