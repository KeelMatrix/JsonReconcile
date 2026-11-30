using System.Runtime.Versioning;
using System.Text;
using KeelMatrix.JsonReconcile;

Environment.SetEnvironmentVariable("KEELMATRIX_NO_TELEMETRY", "1");

static byte[] Utf8(string value) => Encoding.UTF8.GetBytes(value);

var result = JsonReconciler.Reconcile(
    Utf8("""{"title":"A","enabled":false}"""),
    Utf8("""{"title":"B","enabled":false}"""),
    Utf8("""{"title":"A","enabled":true}"""));
Expect(result.MergedValue.GetRawText() == """{"enabled":true,"title":"B"}""");
Console.WriteLine(result.MergedValue.GetRawText());

var current = Utf8("""{"n":2}""");
var conflict = JsonReconciler.Reconcile(Utf8("""{"n":0}"""), Utf8("""{"n":1}"""), current,
    new JsonReconcileOptions(maxInputBytes: 262144, maxConflicts: 128));
Array.Clear(current, 0, current.Length);
var item = conflict.Conflicts.Single();
Expect(item.Path == "/n" && item.Kind == JsonConflictKind.Value && item.Base.Value.GetInt32() == 0 &&
    item.Ours.Value.GetInt32() == 1 && item.Theirs.Value.GetInt32() == 2);
var rejected = JsonReconciler.Reconcile(Utf8("1e1000001"), Utf8("0"), Utf8("0"));
Expect(rejected.Error?.Code == JsonReconcileErrorCode.NumberExponent && rejected.Error.Input == JsonInputRole.Base);

var assembly = typeof(JsonReconciler).Assembly;
var target = ((TargetFrameworkAttribute)assembly.GetCustomAttributes(typeof(TargetFrameworkAttribute), false).Single()).FrameworkName;
#if NETFRAMEWORK
Expect(target == ".NETStandard,Version=v2.0");
#else
Expect(target == ".NETCoreApp,Version=v10.0");
#endif
Console.WriteLine($"Conflict /n; rejection NumberExponent/Base; loaded {target}.");

static void Expect(bool condition)
{
    if (!condition) throw new InvalidOperationException("Package consumer assertion failed.");
}
