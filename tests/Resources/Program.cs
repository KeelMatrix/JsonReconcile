using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using KeelMatrix.JsonReconcile;

Environment.SetEnvironmentVariable("KEELMATRIX_NO_TELEMETRY", "1");

Console.WriteLine($"{RuntimeInformation.FrameworkDescription}, {RuntimeInformation.OSDescription}, " +
    $"{RuntimeInformation.ProcessArchitecture}, {Environment.ProcessorCount} logical processors");
var max = Encoding.UTF8.GetBytes(("[" + string.Join(",", Enumerable.Repeat("0", 65535)) + "]").PadRight(1048576));
Measure("1 MiB / 65536 nodes", max, max, max, JsonReconcileStatus.Merged);

string Wide(IEnumerable<int> keys, int changed) => "{" + string.Join(",", keys.Select(i =>
    $"\"k{i:D5}\":{(i == changed ? 1 : 0)}")) + "}";
byte[] Encode(string s) => Encoding.UTF8.GetBytes(s);
var keys = Enumerable.Range(0, 65000);
Measure("65000 reordered members", Encode(Wide(keys, -1)), Encode(Wide(keys.Reverse(), 0)), Encode(Wide(keys, 1)),
    JsonReconcileStatus.Merged);

string Long(int value) => "{\"" + new string('x', 4096) + "\":{" +
    string.Join(",", Enumerable.Range(0, 4096).Select(i => $"\"{i}\":{value}")) + "}}";
Measure("4096 divergent leaves under one long pointer", Encode(Long(0)), Encode(Long(1)), Encode(Long(2)),
    JsonReconcileStatus.Rejected);

static void Measure(string fixture, byte[] b, byte[] o, byte[] t, JsonReconcileStatus expected)
{
    for (int i = -2; i < 7; i++)
    {
        long allocated = GC.GetAllocatedBytesForCurrentThread();
        long start = Stopwatch.GetTimestamp();
        var result = JsonReconciler.Reconcile(b, o, t);
        var elapsed = Stopwatch.GetElapsedTime(start);
        long bytes = GC.GetAllocatedBytesForCurrentThread() - allocated;
        if (result.Status != expected || (expected == JsonReconcileStatus.Rejected &&
            (result.Error?.Code != JsonReconcileErrorCode.OutputBytes || result.Conflicts.Count != 0)))
            throw new InvalidOperationException(fixture);
        if (i < 0) continue;
        Console.WriteLine($"{fixture}, sample {i + 1}, {elapsed.TotalMilliseconds:F2} ms, {bytes} B");
        if (elapsed.TotalSeconds >= 1 || bytes >= 128 * 1024 * 1024)
            throw new InvalidOperationException($"Resource target exceeded for {fixture}.");
    }
}
